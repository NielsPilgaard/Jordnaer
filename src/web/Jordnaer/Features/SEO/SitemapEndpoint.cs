using System.Net.Mime;
using System.Text;
using System.Xml.Linq;
using Jordnaer.Database;
using Microsoft.EntityFrameworkCore;
using ZiggyCreatures.Caching.Fusion;

namespace Jordnaer.Features.SEO;

public static class SitemapEndpoint
{
	private static readonly XNamespace Namespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

	private static readonly string[] StaticPaths =
	[
		"/", "/groups/discover", "/posts", "/posts/search", "/users", "/about", "/partnere", "/Account/Register"
	];

	public static void MapSitemap(this IEndpointRouteBuilder endpoints) =>
		endpoints.MapGet("/sitemap.xml", GetSitemapAsync).ExcludeFromDescription();

	/// <summary>
	/// Lists public pages, groups and posts. Profiles are left out on purpose, for privacy.
	/// </summary>
	private static async Task<IResult> GetSitemapAsync(
		HttpRequest request,
		IDbContextFactory<JordnaerDbContext> contextFactory,
		IFusionCache fusionCache,
		CancellationToken cancellationToken)
	{
		var paths = await fusionCache.GetOrSetAsync<string[]>(
			"Sitemap:paths",
			(_, innerToken) => GetPathsAsync(contextFactory, innerToken),
			options => options.SetDuration(TimeSpan.FromHours(1)),
			token: cancellationToken);

		var baseUrl = $"{request.Scheme}://{request.Host}";
		var urlSet = new XElement(Namespace + "urlset",
			paths.Select(path => new XElement(Namespace + "url",
				new XElement(Namespace + "loc", baseUrl + path))));

		return Results.Text($"""<?xml version="1.0" encoding="utf-8"?>{urlSet}""", MediaTypeNames.Application.Xml, Encoding.UTF8);
	}

	private static async Task<string[]> GetPathsAsync(
		IDbContextFactory<JordnaerDbContext> contextFactory,
		CancellationToken cancellationToken)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var groupNames = await context.Groups
									  .AsNoTracking()
									  .OrderBy(group => group.CreatedUtc)
									  .Select(group => group.Name)
									  .ToListAsync(cancellationToken);

		var postIds = await context.Posts
								   .AsNoTracking()
								   .OrderBy(post => post.CreatedUtc)
								   .Select(post => post.Id)
								   .ToListAsync(cancellationToken);

		return
		[
			.. StaticPaths,
			.. groupNames.Select(name => $"/groups/{Uri.EscapeDataString(name)}"),
			.. postIds.Select(id => $"/posts/{id}")
		];
	}
}
