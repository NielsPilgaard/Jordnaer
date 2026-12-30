using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Profile;
using Jordnaer.Features.SEO;
using Jordnaer.Pages.Footer;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Core;
using Xunit;
using Group = Jordnaer.Shared.Group;

namespace Jordnaer.Tests.SEO;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class PublicPagesTests(JordnaerWebApplicationFactory factory)
{
	private async Task<Group> AddGroupAsync()
	{
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = $"Legegruppe Århus {Guid.NewGuid():N}",
			ShortDescription = "Vi leger sammen",
			CreatedUtc = DateTime.UtcNow
		};

		var contextFactory = factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();
		context.Groups.Add(group);
		await context.SaveChangesAsync();

		return group;
	}

	private async Task<Group> AddGroupAsync(int? zipCode)
	{
		var group = await AddGroupAsync();
		if (zipCode is not null)
		{
			var locationService = factory.Services.CreateScope().ServiceProvider.GetRequiredService<ILocationService>();
			var location = await locationService.GetLocationFromZipCodeAsync($"{zipCode}");
			group.ApplyZipCodeLocation(location!);

			var contextFactory = factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
			await using var context = await contextFactory.CreateDbContextAsync();
			context.Groups.Update(group);
			await context.SaveChangesAsync();
		}

		return group;
	}

	private static string GroupPath(Group group) => $"/groups/{Uri.EscapeDataString(group.Name)}";

	[Fact]
	public async Task Sitemap_ListsGroups_AndNoRouteTemplatesOrAccountSettings()
	{
		var group = await AddGroupAsync();
		using var client = factory.CreateClient();

		// The sitemap is cached
		await factory.Services.GetRequiredService<ZiggyCreatures.Caching.Fusion.IFusionCache>().ClearAsync();
		var sitemap = await client.GetStringAsync("/sitemap.xml");

		sitemap.Should().Contain($"{GroupPath(group)}</loc>").And.Contain("/groups</loc>");
		sitemap.Should().NotContain("{").And.NotContain("/Account/Manage").And.NotContain("/users</loc>");
	}

	[Theory]
	[InlineData("/groups/findes-ikke")]
	[InlineData("/posts/00000000-0000-0000-0000-000000000001")]
	[InlineData("/findes-ikke")]
	[InlineData("/invite/findes-ikke")]
	public async Task MissingContent_Returns404_WithNotFoundPage(string path)
	{
		using var client = factory.CreateClient();

		var response = await client.GetAsync(path);
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		html.Should().Contain("Siden blev ikke fundet</h4>");
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task InvitePage_IsNotIndexed_AndLinksToSignup_OrToTheGroupWhenClosed(bool isRevoked)
	{
		var group = await AddGroupAsync();
		var link = new GroupInviteLink
		{
			GroupId = group.Id,
			Token = Guid.NewGuid().ToString("N"),
			ExpiresAtUtc = DateTime.UtcNow.AddDays(1),
			RevokedUtc = isRevoked ? DateTime.UtcNow : null
		};
		await using (var context = await factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync())
		{
			context.GroupInviteLinks.Add(link);
			await context.SaveChangesAsync();
		}

		using var client = factory.CreateClient();
		var response = await client.GetAsync($"/invite/{link.Token}");
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain("<meta name=\"robots\" content=\"noindex\"");
		var signupLink = $"/Account/Register?returnUrl={Uri.EscapeDataString($"/invite/{link.Token}")}";
		if (isRevoked)
		{
			html.Should().NotContain(signupLink).And.Contain($"href=\"{GroupPath(group)}\"").And.Contain("Invitationen virker ikke længere");
		}
		else
		{
			html.Should().Contain(signupLink);
		}
	}

	[Fact]
	public async Task GroupPage_HasOneSetOfShareTags_AndSignupLinkBackToGroup()
	{
		var group = await AddGroupAsync();
		using var client = factory.CreateClient();

		var response = await client.GetAsync(GroupPath(group));
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var titles = Regex.Matches(html, "<meta property=\"og:title\" content=\"([^\"]*)\"");
		titles.Should().ContainSingle();
		WebUtility.HtmlDecode(titles[0].Groups[1].Value).Should().Contain(group.Name);
		html.Should().Contain($"/Account/Register?returnUrl={Uri.EscapeDataString(GroupPath(group))}");
	}

	[Fact]
	public async Task GroupPage_HasOneCanonicalLink_OnPublicUrl_WithoutQueryStringOrTrailingSlash()
	{
		var group = await AddGroupAsync();
		using var client = factory.CreateClient();

		var html = await client.GetStringAsync($"{GroupPath(group)}/?utm_source=facebook");
		var baseUrl = new Uri(factory.Services.GetRequiredService<IOptions<AppOptions>>().Value.BaseUrl);

		var links = Regex.Matches(html, "<link rel=\"canonical\" href=\"([^\"]*)\"");
		links.Should().ContainSingle();
		WebUtility.HtmlDecode(links[0].Groups[1].Value).Should().Be(new Uri(baseUrl, GroupPath(group)).AbsoluteUri);
	}

	[Theory]
	[InlineData("WWW.Mini-Moeder.dk")]
	[InlineData("www.mini-moeder.dk:80")]
	public async Task Page_HasCanonicalLink_WhenHostHeaderIsNotNormalized(string host)
	{
		using var client = factory.CreateClient();
		using var request = new HttpRequestMessage(HttpMethod.Get, "/about");
		request.Headers.Host = host;

		using var response = await client.SendAsync(request);
		var html = await response.Content.ReadAsStringAsync();
		var baseUrl = new Uri(factory.Services.GetRequiredService<IOptions<AppOptions>>().Value.BaseUrl);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain($"<link rel=\"canonical\" href=\"{new Uri(baseUrl, "/about").AbsoluteUri}\"");
	}

	[Fact]
	public async Task FailedPage_ShowsErrorPage_InProduction()
	{
		var renders = 0;
		await using var productionFactory = factory.WithWebHostBuilder(builder => builder
			.UseEnvironment("Production")
			.UseSetting("GrafanaLoki:Uri", "http://localhost")
			.UseSetting("GrafanaLoki:Login", "test")
			.UseSetting("GrafanaLoki:Password", "test")
			.UseSetting("ElmahIo:ApiKey", "test")
			.UseSetting("ElmahIo:LogId", Guid.Empty.ToString())
			.UseSetting("Authentication:Schemes:Facebook:AppId", "test")
			.UseSetting("Authentication:Schemes:Facebook:AppSecret", "test")
			.UseSetting("Authentication:Schemes:Microsoft:ClientId", "test")
			.UseSetting("Authentication:Schemes:Microsoft:ClientSecret", "test")
			.UseSetting("Authentication:Schemes:Google:ClientId", "test")
			.UseSetting("Authentication:Schemes:Google:ClientSecret", "test")
			.ConfigureTestServices(services => services
				// Replaces the production logger, so nothing is sent to Loki or elmah.io
				.AddSerilog(Logger.None)
				.AddScoped<IComponentActivator>(provider => new FailingActivator(
					provider, type => type == typeof(MetadataComponent) && Interlocked.Increment(ref renders) == 1))));
		using var client = productionFactory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = new Uri("https://localhost")
		});

		using var response = await client.GetAsync("/contact?utm_source=facebook");
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
		html.Should().Contain("Noget gik galt</h4>");
		html.Should().Contain("href=\"https://localhost/contact?utm_source=facebook\"", "the user can try the failed page again");
	}

	[Fact]
	public async Task PageThatThrows_ShowsErrorInsteadOfBlankPage()
	{
		await using var failingFactory = factory.WithWebHostBuilder(builder => builder
			.ConfigureTestServices(services => services
				.AddScoped<IComponentActivator>(provider => new ReplacingActivator(provider, typeof(Contact), typeof(ThrowingPage)))));
		using var client = failingFactory.CreateClient();

		using var response = await client.GetAsync("/contact?utm_source=facebook");
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
		html.Should().Contain("Noget gik galt</h4>");
		html.Should().Contain("href=\"http://localhost/contact?utm_source=facebook\"", "the user can try the failed page again");
	}

	private sealed class ReplacingActivator(IServiceProvider provider, Type original, Type replacement) : IComponentActivator
	{
		public IComponent CreateInstance(Type componentType) =>
			(IComponent)ActivatorUtilities.CreateInstance(provider, componentType == original ? replacement : componentType);
	}

	private sealed class ThrowingPage : ComponentBase
	{
		protected override void OnInitialized() => throw new InvalidOperationException("Simulated page failure");
	}

	private sealed class FailingActivator(IServiceProvider provider, Func<Type, bool> shouldFail) : IComponentActivator
	{
		public IComponent CreateInstance(Type componentType) => shouldFail(componentType)
			? throw new InvalidOperationException("Simulated page failure")
			: (IComponent)ActivatorUtilities.CreateInstance(provider, componentType);
	}

	[Fact]
	public async Task OldPartnersPath_RedirectsPermanently_AndKeepsQueryString()
	{
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

		using var redirect = await client.GetAsync("/partners?utm_source=facebook");
		using var page = await client.GetAsync("/partnere");

		redirect.StatusCode.Should().Be(HttpStatusCode.MovedPermanently);
		redirect.Headers.Location?.OriginalString.Should().Be("/partnere?utm_source=facebook");
		page.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	/// <summary>
	/// The E2E tests run without the button.
	/// </summary>
	[Fact]
	public async Task BlazorPage_HasFeedbackButton()
	{
		await using var feedbackFactory = factory.WithWebHostBuilder(builder => builder
			.ConfigureTestServices(services => services
				.Configure<AppOptions>(options => options.FeedbackKey = "kfb_pub_test")));
		using var client = feedbackFactory.CreateClient();

		var html = await client.GetStringAsync("/contact");

		html.Should().MatchRegex("app\\.kupro\\.dk/feedback/embed\\.js\" data-key=\"kfb_pub_test\"");
	}

	[Fact]
	public async Task Pages_DoNotLoadMapOrCropperLibraries_UpFront()
	{
		using var client = factory.CreateClient();

		var html = await client.GetStringAsync("/contact");

		// The import map lists every script without loading it, so only look at the tags
		var loaded = Regex.Matches(html, "<(?:script|link)[^>]+(?:href|src)=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();
		loaded.Should().Contain(asset => asset.Contains("leaflet-interop"));
		loaded.Should().NotContain(asset =>
			asset.Contains("unpkg.com") || asset.Contains("cropper.min") || asset.Contains("marker-cluster"));
	}

	[Fact]
	public async Task Fonts_InStylesheet_Exist()
	{
		using var client = factory.CreateClient();

		var css = await client.GetStringAsync("/css/fonts.css");
		var fonts = Regex.Matches(css, @"url\('(/fonts/[^']+)'\)").Select(match => match.Groups[1].Value).ToList();

		fonts.Should().HaveCount(4);
		foreach (var font in fonts)
		{
			using var response = await client.GetAsync(font);
			response.StatusCode.Should().Be(HttpStatusCode.OK, font);
			response.Content.Headers.ContentType?.MediaType.Should().Be("font/woff2");
		}
	}

	[Fact]
	public async Task DefaultShareImage_Exists()
	{
		using var client = factory.CreateClient();

		var html = await client.GetStringAsync("/");
		var image = Regex.Match(html, "<meta property=\"og:image\" content=\"([^\"]*)\"").Groups[1].Value;
		var response = await client.GetAsync(new Uri(image).AbsolutePath);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task GroupsPage_LinksToGroups()
	{
		var group = await AddGroupAsync();
		using var client = factory.CreateClient();

		// The unfiltered search is cached
		await factory.Services.GetRequiredService<ZiggyCreatures.Caching.Fusion.IFusionCache>().ClearAsync();
		var html = await client.GetStringAsync("/groups");

		html.Should().Contain($"href=\"{GroupPath(group)}\"");
	}

	[Theory]
	[InlineData("8000", "Aarhus C")]
	[InlineData("5000", "Odense C")]
	public async Task GroupsPage_ShowsNearestGroupsFirst_AndGroupsWithoutLocationLast(string zipCode, string city)
	{
		var withoutLocation = await AddGroupAsync(null);
		var odense = await AddGroupAsync(5000);
		var aarhus = await AddGroupAsync(8000);
		using var client = factory.CreateClient();

		var html = await client.GetStringAsync($"/groups?postnummer={zipCode}");

		Group[] expected = zipCode == "8000" ? [aarhus, odense, withoutLocation] : [odense, aarhus, withoutLocation];
		expected.Select(group => html.IndexOf($"href=\"{GroupPath(group)}\"", StringComparison.Ordinal))
				.Should().BeInAscendingOrder().And.NotContain(-1);
		html.Should().Contain($"{zipCode} {city}");
	}

	[Theory]
	[InlineData("9999", "Vi kunne ikke finde det postnummer")]
	[InlineData("80", "Vi kunne ikke finde det postnummer")]
	[InlineData("", "Skriv dit postnummer")]
	public async Task GroupsPage_ShowsAllGroups_AndAMessage_WhenZipCodeIsUnknownOrEmpty(string zipCode, string message)
	{
		var group = await AddGroupAsync(8000);
		using var client = factory.CreateClient();

		// The unfiltered search is cached
		await factory.Services.GetRequiredService<ZiggyCreatures.Caching.Fusion.IFusionCache>().ClearAsync();
		var html = await client.GetStringAsync($"/groups?postnummer={zipCode}");

		html.Should().Contain($"href=\"{GroupPath(group)}\"").And.Contain(message);
	}

	[Theory]
	[InlineData("/groups/discover?postnummer=8000", "/groups?postnummer=8000")]
	[InlineData("/groups/discover", "/groups")]
	[InlineData("/groups/my-groups", "/groups")]
	[InlineData("/posts/search?kategori=Legeaftale", "/posts?kategori=Legeaftale")]
	public async Task OldPages_RedirectPermanently_AndKeepTheQueryString(string oldPath, string newPath)
	{
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

		using var response = await client.GetAsync(oldPath);

		response.StatusCode.Should().Be(HttpStatusCode.MovedPermanently);
		response.Headers.Location?.OriginalString.Should().Be(newPath);
	}

	[Fact]
	public async Task PageAssets_AreServedCompressed()
	{
		using var client = factory.CreateClient();

		var html = await client.GetStringAsync("/contact");
		var assets = Regex.Matches(html, "(?:href|src)=\"(/?[^\":]+\\.(?:css|js))\"")
						  .Select(match => "/" + match.Groups[1].Value.TrimStart('/'))
						  .ToList();

		var uncompressed = new List<string>();
		foreach (var asset in assets)
		{
			using var request = new HttpRequestMessage(HttpMethod.Get, asset);
			request.Headers.AcceptEncoding.ParseAdd("gzip");
			using var response = await client.SendAsync(request);

			if (!response.Content.Headers.ContentEncoding.Contains("gzip"))
			{
				uncompressed.Add(asset);
			}
		}

		assets.Should().Contain(asset => asset.Contains("MudBlazor"));
		uncompressed.Should().BeEmpty();
	}
}
