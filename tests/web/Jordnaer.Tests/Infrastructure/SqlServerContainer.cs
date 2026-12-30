using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Testcontainers.MsSql;
using Xunit;

namespace Jordnaer.Tests.Infrastructure;

public class SqlServerContainer<TDbContext> : IAsyncLifetime where TDbContext : DbContext
{
	public readonly MsSqlContainer Container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
		.WithName($"SqlServerTestcontainer-{Guid.NewGuid()}")
		.Build();

	public TDbContext CreateContext(params IInterceptor[] interceptors) => (TDbContext)Activator
		.CreateInstance(typeof(TDbContext),
						new DbContextOptionsBuilder<TDbContext>()
							.UseSqlServer(_connectionString, options => options.UseNetTopologySuite())
							.AddInterceptors(interceptors)
							.Options)!;

	private string _connectionString = null!;

	public virtual async Task InitializeAsync()
	{
		await Container.StartAsync();

		_connectionString = Container.GetConnectionString();

		await using var context = CreateContext();

		await context.Database.EnsureCreatedAsync();
	}

	public virtual async Task DisposeAsync() => await Container.DisposeAsync();
}
