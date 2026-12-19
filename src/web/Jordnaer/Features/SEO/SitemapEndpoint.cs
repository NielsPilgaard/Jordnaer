using System.Net.Mime;
using System.Text;
using System.Xml.Linq;
using Jordnaer.Database;
using Microsoft.EntityFrameworkCore;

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

		var paths = StaticPaths
					.Concat(groupNames.Select(name => $"/groups/{Uri.EscapeDataString(name)}"))
					.Concat(postIds.Select(id => $"/posts/{id}"));

		var baseUrl = $"{request.Scheme}://{request.Host}";
		var urlSet = new XElement(Namespace + "urlset",
			paths.Select(path => new XElement(Namespace + "url",
				new XElement(Namespace + "loc", baseUrl + path))));

		return Results.Text($"""<?xml version="1.0" encoding="utf-8"?>{urlSet}""", MediaTypeNames.Application.Xml, Encoding.UTF8);
	}
}
