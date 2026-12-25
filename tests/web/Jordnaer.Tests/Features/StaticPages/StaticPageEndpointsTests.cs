using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.StaticPages;
using Jordnaer.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Serilog;
using Serilog.Core;
using Xunit;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace Jordnaer.Tests.Features.StaticPages;

/// <summary>
/// Needs the static pages: run 'npm ci' and 'npm run build' in the site folder first.
/// </summary>
[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class StaticPageEndpointsTests(JordnaerWebApplicationFactory factory)
{
	public static TheoryData<string> Paths => ["/", .. StaticPageEndpoints.Paths];

	[Theory]
	[MemberData(nameof(Paths))]
	public async Task Page_IsStaticHtml_WithPublicCanonicalUrl_AndPinchZoom(string path)
	{
		using var client = factory.CreateClient();

		using var response = await client.GetAsync(path);
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.ToString().Should().Be("text/html; charset=utf-8");
		html.Should().Contain($"<link rel=\"canonical\" href=\"https://mini-moeder.dk{path}\">");
		html.Should().NotContain("blazor").And.NotContain("_content/");
		html.Should().NotContain("maximum-scale").And.NotContain("user-scalable");
		html.Should().NotMatchRegex(@"\p{L}<a ", "Astro drops a line break before a link, so it needs an explicit space");
	}

	[Theory]
	[MemberData(nameof(Paths))]
	public async Task Page_LinksOnlyToPagesAndAssetsThatExist(string path)
	{
		using var client = factory.CreateClient();
		var html = await client.GetStringAsync(path);

		var links = Regex.Matches(html, "(?:href|src)=\"(/[^\"]*)\"").Select(match => match.Groups[1].Value).Distinct().ToList();

		links.Should().Contain(link => link.StartsWith("/_astro/")).And.Contain(StaticPageEndpoints.Paths[0]);
		foreach (var link in links)
		{
			using var request = new HttpRequestMessage(HttpMethod.Get, link);
			request.Headers.AcceptEncoding.ParseAdd("gzip");
			using var response = await client.SendAsync(request);

			response.StatusCode.Should().Be(HttpStatusCode.OK, link);
			if (link.EndsWith(".css"))
			{
				response.Content.Headers.ContentEncoding.Should().Contain("gzip", link);
			}
		}
	}

	[Fact]
	public async Task Page_IsNotSentAgain_WhenItHasNotChanged()
	{
		using var client = factory.CreateClient();
		using var first = await client.GetAsync("/about");

		using var request = new HttpRequestMessage(HttpMethod.Get, "/about");
		request.Headers.IfNoneMatch.Add(first.Headers.ETag!);
		using var second = await client.SendAsync(request);

		first.Headers.CacheControl!.NoCache.Should().BeTrue();
		second.StatusCode.Should().Be(HttpStatusCode.NotModified);
	}

	[Fact]
	public async Task LandingPage_IsCheckedOnEachVisit_AndNeverStoredByProxies()
	{
		using var client = factory.CreateClient();

		using var response = await client.GetAsync("/?utm_source=facebook");

		// The dashboard has the same URL
		response.Headers.CacheControl?.NoCache.Should().BeTrue();
		response.Headers.CacheControl?.Private.Should().BeTrue();
	}

	[Theory]
	[InlineData("https://mini-moeder.dk/", true)]
	[InlineData("https://mini-moeder.dk/?utm_source=facebook", true)]
	[InlineData("https://mini-moeder.dk/about", true)]
	[InlineData("https://mini-moeder.dk/Account/Login", false)]
	[InlineData("https://www.facebook.com/", false)]
	[InlineData("https://www.facebook.com/about", false)]
	[InlineData("", false)]
	[InlineData(null, false)]
	public void IsStaticPage_IsTrue_OnlyForStaticPagesOnThisSite(string? referrer, bool expected) =>
		StaticPageEndpoints.IsStaticPage(referrer, "https://mini-moeder.dk/").Should().Be(expected);

	[Fact]
	public async Task Page_AnswersHeadRequests()
	{
		using var client = factory.CreateClient();

		using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/about"));

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Page_IsCompressedOverHttps_ButBlazorPagesAreNot_InProduction()
	{
		await using var productionFactory = factory.WithWebHostBuilder(builder => builder
			.UseEnvironment("Production")
			.UseSetting("GrafanaLoki:Uri", "http://localhost")
			.UseSetting("GrafanaLoki:Login", "test")
			.UseSetting("GrafanaLoki:Password", "test")
			.UseSetting("ElmahIo:ApiKey", "test")
			.UseSetting("ElmahIo:LogId", $"{Guid.NewGuid()}")
			.UseSetting("Authentication:Schemes:Facebook:AppId", "test")
			.UseSetting("Authentication:Schemes:Facebook:AppSecret", "test")
			.UseSetting("Authentication:Schemes:Google:ClientId", "test")
			.UseSetting("Authentication:Schemes:Google:ClientSecret", "test")
			.UseSetting("Authentication:Schemes:Microsoft:ClientId", "test")
			.UseSetting("Authentication:Schemes:Microsoft:ClientSecret", "test")
			// Replaces the production logger, so nothing is sent to Loki or elmah.io
			.ConfigureTestServices(services => services.AddSerilog(Logger.None)));
		using var client = productionFactory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = new Uri("https://localhost")
		});
		client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("br");

		using var staticPage = await client.GetAsync("/about");
		using var blazorPage = await client.GetAsync("/contact");

		staticPage.Content.Headers.ContentEncoding.Should().Equal("br");
		blazorPage.StatusCode.Should().Be(HttpStatusCode.OK);
		blazorPage.Content.Headers.ContentEncoding.Should().BeEmpty("pages with personal content could leak secrets");
	}

	[Fact]
	public async Task MissingPages_AreLogged_WithBuildInstructions()
	{
		var contentRoot = Directory.CreateTempSubdirectory();
		try
		{
			var pages = contentRoot.CreateSubdirectory("StaticPages");
			await File.WriteAllTextAsync(Path.Combine(pages.FullName, "about.html"), "");
			var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = contentRoot.FullName });
			var provider = Substitute.For<ILoggerProvider>();
			var logger = Substitute.For<ILogger>();
			logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
			provider.CreateLogger(Arg.Any<string>()).Returns(logger);
			builder.Logging.ClearProviders().AddProvider(provider);
			await using var app = builder.Build();

			app.MapStaticPages();

			var error = logger.ReceivedCalls().Single(call => call.GetArguments().Contains(LogLevel.Error)).GetArguments()[2]!.ToString();
			error.Should().Contain("/, /privacy").And.Contain("npm run build").And.NotContain("/about");
		}
		finally
		{
			contentRoot.Delete(recursive: true);
		}
	}

	[Fact]
	public async Task Visits_AreCounted()
	{
		using var client = factory.CreateClient();
		using var counter = new CountingListener(JordnaerMetrics.VisitsCounter);

		using var response = await client.PostAsync("/visits", null);

		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		counter.Total.Should().Be(1);
	}
}
