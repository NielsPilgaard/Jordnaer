using System.Net.Sockets;
using Jordnaer.Database;
using Jordnaer.Shared;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using Testcontainers.Azurite;
using Testcontainers.MsSql;

namespace Jordnaer.E2E.Tests.Infrastructure;

public class E2eWebApplicationFactory : WebApplicationFactory<Program>, IAsyncDisposable
{
	/// <summary>
	/// The actual base URL the app is listening on (e.g. http://127.0.0.1:5123).
	/// Available after <see cref="InitializeAsync"/> completes.
	/// </summary>
	public string ServerAddress => _appContainer is not null
		? $"http://127.0.0.1:{_appPort}"
		: ServerServices
			.GetRequiredService<IServer>()
			.Features.Get<IServerAddressesFeature>()!
			.Addresses.First()
			.TrimEnd('/');

	/// <summary>
	/// <see cref="WebApplicationFactory{TEntryPoint}.Services"/> belongs to a second host, with a cache of its own.
	/// When the app runs in a container, it is the only host, and shares just the database with the app.
	/// </summary>
	public IServiceProvider ServerServices => _kestrelHost?.Services ?? Services;

	public FakeEmailServer Emails { get; } = new();

	public const string UserAEmail = "user-a@e2e.test";
	public const string UserAPassword = "E2eUserA!1";
	public const string UserBEmail = "user-b@e2e.test";
	public const string UserBPassword = "E2eUserB!1";

	/// <summary>
	/// Exists from the start and is never changed, so tests can use it no matter what the app has cached.
	/// It has more members than other test groups, so the landing page shows it.
	/// </summary>
	public const string SeededGroupName = "Skovgruppen & venner i Risskov";

	private const string HostFromContainer = "host.docker.internal";

	private IHost? _kestrelHost;
	private IContainer? _appContainer;
	private int _appPort;

	private readonly MsSqlContainer _msSqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
		.WithName($"SqlServerE2E-{Guid.NewGuid()}")
		.Build();

	private readonly AzuriteContainer _azureBlobStorageContainer = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest")
		.WithName($"AzuriteE2E-{Guid.NewGuid()}")
		.WithInMemoryPersistence()
		.WithCommand("--skipApiVersionCheck")
		.Build();

	public async Task InitializeAsync()
	{
		await _msSqlContainer.StartAsync();
		await _azureBlobStorageContainer.StartAsync();
		await Emails.StartAsync();

		// Boot the app — this triggers CreateHost which starts both the TestServer
		// and the real Kestrel host.
		_ = Services;

		if (_kestrelHost is not null)
		{
			await WaitForKestrelAsync();
		}

		await SeedUsersAsync();
		await SeedGroupAsync();

		if (TestConfiguration.Values.Image is { } image)
		{
			_appPort = GetFreePort();
			_appContainer = CreateAppContainer(image);
			await _appContainer.StartAsync();
		}
	}

	/// <summary>
	/// Uses the defaults of the image, so the app runs in production mode. The settings are the ones production needs.
	/// </summary>
	private IContainer CreateAppContainer(string image) =>
		new ContainerBuilder(image)
			.WithName($"MiniMoederE2E-{Guid.NewGuid()}")
			// The app also connects to its own address, so the port has to be the same inside the container
			.WithPortBinding(_appPort, _appPort)
			.WithExtraHost(HostFromContainer, "host-gateway")
			// Nothing may reach the real error log
			.WithExtraHost("api.elmah.io", "127.0.0.1")
			.WithEnvironment(new Dictionary<string, string>
			{
				[$"ConnectionStrings__{nameof(JordnaerDbContext)}"] = FromContainer(_msSqlContainer.GetConnectionString(), _msSqlContainer, MsSqlBuilder.MsSqlPort, ','),
				["ConnectionStrings__AzureBlobStorage"] = FromContainer(_azureBlobStorageContainer.GetConnectionString(), _azureBlobStorageContainer, AzuriteBuilder.BlobPort, ':'),
				["ASPNETCORE_HTTP_PORTS"] = _appPort.ToString(),
				["App__FeedbackKey"] = "",
				["ConnectionStrings__AzureEmailService"] = GetEmailConnectionString(HostFromContainer),
				["GrafanaLoki__Uri"] = "http://127.0.0.1",
				["GrafanaLoki__Login"] = "test",
				["GrafanaLoki__Password"] = "test",
				["ElmahIo__ApiKey"] = "test",
				["ElmahIo__LogId"] = Guid.NewGuid().ToString(),
				["Authentication__Schemes__Facebook__AppId"] = "test",
				["Authentication__Schemes__Facebook__AppSecret"] = "test",
				["Authentication__Schemes__Google__ClientId"] = "test",
				["Authentication__Schemes__Google__ClientSecret"] = "test",
				["Authentication__Schemes__Microsoft__ClientId"] = "test",
				["Authentication__Schemes__Microsoft__ClientSecret"] = "test"
			})
			.WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort((ushort)_appPort).ForPath("/health")))
			.Build();

	/// <summary>
	/// Uses the IP address, because the Azure client can't find the storage account when the emulator has a host name.
	/// </summary>
	private static string FromContainer(string connectionString, IContainer container, ushort port, char separator) =>
		connectionString.Replace($"{container.Hostname}{separator}{container.GetMappedPublicPort(port)}", $"{container.IpAddress}{separator}{port}");

	/// <summary>
	/// The operating system hands out ports above this range by itself, so another program could take one before the app starts.
	/// </summary>
	private static int GetFreePort()
	{
		while (true)
		{
			var port = Random.Shared.Next(20_000, 30_000);
			try
			{
				using var listener = new TcpListener(System.Net.IPAddress.Any, port);
				listener.Start();
				return port;
			}
			catch (SocketException)
			{
				// In use
			}
		}
	}

	private string GetEmailConnectionString(string host) =>
		$"endpoint=http://{host}:{Emails.Port}/;accesskey={Convert.ToBase64String("test"u8)}";

	public override async ValueTask DisposeAsync()
	{
		if (_appContainer is not null)
		{
			var (output, errors) = await _appContainer.GetLogsAsync();
			await File.WriteAllTextAsync("app-container.log", output + errors);
			await _appContainer.DisposeAsync();
		}

		if (_kestrelHost is not null)
		{
			await _kestrelHost.StopAsync();
			_kestrelHost.Dispose();
		}

		await Emails.DisposeAsync();
		await _msSqlContainer.DisposeAsync();
		await _azureBlobStorageContainer.DisposeAsync();
		await base.DisposeAsync();
	}

	protected override IHost CreateHost(IHostBuilder builder)
	{
		// Build the standard TestServer host that WebApplicationFactory expects.
		// This keeps all WebApplicationFactory internals (Services, Server cast, etc.) happy.
		var testServerHost = base.CreateHost(builder);
		if (TestConfiguration.Values.Image is not null)
		{
			return testServerHost;
		}

		// Now build a second host with a real Kestrel server on a random loopback port
		// so that Playwright (an out-of-process browser) can connect via a real TCP socket.
		builder.ConfigureWebHost(webHostBuilder =>
			webHostBuilder.UseKestrel(o => o.Listen(System.Net.IPAddress.Loopback, 0)));

		_kestrelHost = builder.Build();
		_kestrelHost.Start();

		return testServerHost;
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder.UseSetting($"ConnectionStrings:{nameof(JordnaerDbContext)}", _msSqlContainer.GetConnectionString());

		builder.UseSetting("ConnectionStrings:AzureBlobStorage", _azureBlobStorageContainer.GetConnectionString());

		builder.UseSetting("ConnectionStrings:AzureEmailService", GetEmailConnectionString("127.0.0.1"));

		// Pages aren't done loading until the feedback script is, so tests would fail when Kupro is slow
		builder.UseSetting("App:FeedbackKey", "");

		builder.ConfigureLogging(loggingBuilder =>
		{
			loggingBuilder.ClearProviders();
			loggingBuilder.SetMinimumLevel(LogLevel.Information);
			loggingBuilder.AddProvider(new NUnitLoggerProvider(LogLevel.Information));
		});
	}

	/// <summary>
	/// Both hosts come from the same builder, so <c>Start()</c> on the Kestrel host can return
	/// before the app has started and <see cref="ServerAddress"/> has a value.
	/// </summary>
	private async Task WaitForKestrelAsync()
	{
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var lifetime = _kestrelHost!.Services.GetRequiredService<IHostApplicationLifetime>();

		await using var registration = lifetime.ApplicationStarted.Register(started.SetResult);

		await started.Task.WaitAsync(TimeSpan.FromMinutes(1));
	}

	private async Task SeedGroupAsync()
	{
		await using var context = await ServerServices.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync();

		var owner = await context.UserProfiles.SingleAsync(user => user.UserName == UserBEmail);
		// Development data
		var members = await context.UserProfiles.Where(user => !user.UserName!.EndsWith("@e2e.test")).Take(10).ToListAsync();
		var location = new Point(10.23, 56.19) { SRID = 4326 };
		var groupId = Guid.NewGuid();
		context.Groups.Add(new Group
		{
			Id = groupId,
			Name = SeededGroupName,
			ShortDescription = "Vi leger i skoven hver onsdag",
			Address = "Hemmelig Vej 7",
			ZipCode = 8240,
			City = "Risskov",
			Location = location,
			ZipCodeLocation = location,
			CreatedUtc = DateTime.UtcNow,
			Memberships =
			[
				new GroupMembership
				{
					GroupId = groupId,
					UserProfileId = owner.Id,
					MembershipStatus = MembershipStatus.Active,
					OwnershipLevel = OwnershipLevel.Owner,
					PermissionLevel = PermissionLevel.Admin
				},
				.. members.Select(member => new GroupMembership
				{
					GroupId = groupId,
					UserProfileId = member.Id,
					MembershipStatus = MembershipStatus.Active,
					PermissionLevel = PermissionLevel.Write
				})
			]
		});
		await context.SaveChangesAsync();
	}

	private async Task SeedUsersAsync()
	{
		// Use the Kestrel host's services so we hit the same DB the real server uses.
		await using var scope = ServerServices.CreateAsyncScope();
		var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await dbContextFactory.CreateDbContextAsync();

		await context.Database.MigrateAsync();

		var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

		await CreateTestUserAsync(userManager, context, UserAEmail, UserAPassword, "User", "A");
		await CreateTestUserAsync(userManager, context, UserBEmail, UserBPassword, "User", "B");
	}

	private static async Task CreateTestUserAsync(
		UserManager<ApplicationUser> userManager,
		JordnaerDbContext context,
		string email,
		string password,
		string firstName,
		string lastName)
	{
		var existing = await userManager.FindByEmailAsync(email);
		if (existing is not null)
		{
			// User exists — ensure the matching UserProfile also exists
			var existingProfile = await context.UserProfiles
				.AsNoTracking()
				.FirstOrDefaultAsync(p => p.Id == existing.Id);

			if (existingProfile is null)
			{
				context.UserProfiles.Add(new UserProfile
				{
					Id = existing.Id,
					UserName = email,
					FirstName = firstName,
					LastName = lastName
				});
				await context.SaveChangesAsync();
			}

			return;
		}

		var user = new ApplicationUser
		{
			UserName = email,
			Email = email,
			EmailConfirmed = true
		};

		var result = await userManager.CreateAsync(user, password);
		if (!result.Succeeded)
		{
			throw new InvalidOperationException(
				$"Failed to create test user '{email}': {string.Join(", ", result.Errors.Select(e => e.Description))}");
		}

		// Create a matching UserProfile so the user appears in the app properly
		context.UserProfiles.Add(new UserProfile
		{
			Id = user.Id,
			UserName = email,
			FirstName = firstName,
			LastName = lastName
		});
		await context.SaveChangesAsync();
	}
}
