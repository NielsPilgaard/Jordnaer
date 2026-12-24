using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Jordnaer.Extensions;
using Jordnaer.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jordnaer.Tests.SEO;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class StaticPagesTests(JordnaerWebApplicationFactory factory)
{
	private string ContentRoot => factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

	private async Task<string> ReadPageAsync(string file)
	{
		WebApplicationExtensions.HasStaticPages(ContentRoot).Should()
								.BeTrue("these tests need the static pages: run 'npm ci' and 'npm run build' in site/");

		return await File.ReadAllTextAsync(Path.Combine(ContentRoot, "StaticPages", file));
	}

	[Fact]
	public async Task Page_HasPublicCanonicalUrl_AndAllowsPinchZoom()
	{
		var html = await ReadPageAsync("about.html");

		html.Should().Contain("<link rel=\"canonical\" href=\"https://mini-moeder.dk/about\">");
		html.Should().NotContain("maximum-scale").And.NotContain("user-scalable");
	}

	[Fact]
	public async Task Page_LoadsNoBlazorOrMudBlazor()
	{
		var html = await ReadPageAsync("about.html");

		html.Should().NotContain("blazor").And.NotContain("_content/");
	}

	[Fact]
	public async Task PageAssets_ExistInTheApp_AndStylesheetsAreCompressed()
	{
		var html = await ReadPageAsync("about.html");
		using var client = factory.CreateClient();

		// Links to pages have no file extension
		var assets = Regex.Matches(html, "(?:href|src)=\"(/[^\"]+\\.[a-z0-9]+)\"").Select(match => match.Groups[1].Value).Distinct().ToList();

		assets.Should().Contain(asset => asset.StartsWith("/_astro/") && asset.EndsWith(".css"));
		foreach (var asset in assets)
		{
			using var request = new HttpRequestMessage(HttpMethod.Get, asset);
			request.Headers.AcceptEncoding.ParseAdd("gzip");
			using var response = await client.SendAsync(request);

			response.StatusCode.Should().Be(HttpStatusCode.OK, asset);
			if (asset.EndsWith(".css"))
			{
				response.Content.Headers.ContentEncoding.Should().Contain("gzip", asset);
			}
		}
	}

	[Fact]
	public void HasStaticPages_IsFalse_WhenFolderIsMissingOrEmpty()
	{
		var contentRoot = Directory.CreateTempSubdirectory();
		try
		{
			WebApplicationExtensions.HasStaticPages(contentRoot.FullName).Should().BeFalse();

			var pages = contentRoot.CreateSubdirectory("StaticPages");
			WebApplicationExtensions.HasStaticPages(contentRoot.FullName).Should().BeFalse();

			File.WriteAllText(Path.Combine(pages.FullName, "about.html"), "");
			WebApplicationExtensions.HasStaticPages(contentRoot.FullName).Should().BeTrue();
		}
		finally
		{
			contentRoot.Delete(recursive: true);
		}
	}
}
