using Jordnaer.Features.Metrics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace Jordnaer.Features.StaticPages;

/// <summary>
/// Serves the pages with fixed text, which are built from the site folder.
/// </summary>
public static class StaticPageEndpoints
{
	internal static readonly string[] Paths = ["/about", "/privacy", "/terms", "/operation", "/how-do-i/delete-my-user"];

	public static void MapStaticPages(this WebApplication app)
	{
		var folder = Path.Combine(app.Environment.ContentRootPath, "StaticPages");
		var missing = Paths.Where(path => !GetFile(folder, path).Exists).ToList();
		if (missing.Count > 0)
		{
			app.Logger.LogError("Static pages are missing from {Folder}: {Pages}. " +
								"Build them by running 'npm ci' and 'npm run build' in the site folder.", folder, missing);
		}

		foreach (var path in Paths)
		{
			app.MapMethods(path, [HttpMethods.Get, HttpMethods.Head], (HttpContext context) => GetPage(context, GetFile(folder, path)))
			   .ExcludeFromDescription();
		}

		// Blazor counts visits to its own pages, see MainLayout
		app.MapPost("/visits", () =>
		{
			JordnaerMetrics.VisitsCounter.Add(1);
			return Results.NoContent();
		}).ExcludeFromDescription();
	}

	private static IResult GetPage(HttpContext context, FileInfo file)
	{
		// Compression over HTTPS is off by default, because it can leak secrets. These pages have none.
		if (context.Features.Get<IHttpsCompressionFeature>() is { } compression)
		{
			compression.Mode = HttpsCompressionMode.Compress;
		}

		// Browsers may keep the page, but must check for a new version, so a deploy is visible right away
		context.Response.Headers.CacheControl = "no-cache";

		return Results.File(file.FullName,
			"text/html; charset=utf-8",
			entityTag: new EntityTagHeaderValue($"\"{file.LastWriteTimeUtc.Ticks:x}-{file.Length:x}\""));
	}

	private static FileInfo GetFile(string folder, string path) => new(Path.Combine(folder, $"{path.TrimStart('/')}.html"));
}
