using Jordnaer.Features.Metrics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace Jordnaer.Features.StaticPages;

/// <summary>
/// Serves the landing page and the pages with fixed text, which are built from the site folder.
/// </summary>
public static class StaticPageEndpoints
{
	internal static readonly string[] Paths = ["/about", "/privacy", "/terms", "/operation", "/how-do-i/delete-my-user"];

	private const string LandingPagePath = "/";

	/// <summary>
	/// Shows logged-out visitors the static landing page. Logged-in users continue to their dashboard, which has the same URL.
	/// </summary>
	public static void UseStaticLandingPage(this WebApplication app)
	{
		var folder = GetFolder(app);

		app.Use((context, next) =>
			HttpMethods.IsGet(context.Request.Method) &&
			context.Request.Path == LandingPagePath &&
			context.User.Identity?.IsAuthenticated != true
				? GetPage(context, GetFile(folder, LandingPagePath), "private, no-cache").ExecuteAsync(context)
				: next(context));
	}

	public static void MapStaticPages(this WebApplication app)
	{
		var folder = GetFolder(app);
		var missing = Paths.Prepend(LandingPagePath).Where(path => !GetFile(folder, path).Exists).ToList();
		if (missing.Count > 0)
		{
			app.Logger.LogError("Static pages are missing from {Folder}: {Pages}. " +
								"Build them by running 'npm ci' and 'npm run build' in the site folder.", folder, missing);
		}

		foreach (var path in Paths)
		{
			app.MapMethods(path, [HttpMethods.Get, HttpMethods.Head], (HttpContext context) => GetPage(context, GetFile(folder, path), "no-cache"))
			   .ExcludeFromDescription();
		}

		// Blazor counts visits to its own pages, see MainLayout
		app.MapPost("/visits", () =>
		{
			JordnaerMetrics.VisitsCounter.Add(1);
			return Results.NoContent();
		}).ExcludeFromDescription();
	}

	/// <summary>
	/// True when <paramref name="referrer"/> is a static page on this site, which means the visit has been counted already.
	/// </summary>
	internal static bool IsStaticPage(string? referrer, string baseUri) =>
		Uri.TryCreate(referrer, UriKind.Absolute, out var uri) &&
		new Uri(baseUri).IsBaseOf(uri) &&
		Paths.Prepend(LandingPagePath).Contains(uri.AbsolutePath, StringComparer.OrdinalIgnoreCase);

	private static IResult GetPage(HttpContext context, FileInfo file, string cacheControl)
	{
		// Compression over HTTPS is off by default, because it can leak secrets. These pages have none.
		if (context.Features.Get<IHttpsCompressionFeature>() is { } compression)
		{
			compression.Mode = HttpsCompressionMode.Compress;
		}

		// Browsers may keep the page, but must check for a new version, so a deploy is visible right away
		context.Response.Headers.CacheControl = cacheControl;

		return Results.File(file.FullName,
			"text/html; charset=utf-8",
			entityTag: new EntityTagHeaderValue($"\"{file.LastWriteTimeUtc.Ticks:x}-{file.Length:x}\""));
	}

	private static string GetFolder(WebApplication app) => Path.Combine(app.Environment.ContentRootPath, "StaticPages");

	private static FileInfo GetFile(string folder, string path) =>
		new(Path.Combine(folder, path == LandingPagePath ? "index.html" : $"{path.TrimStart('/')}.html"));
}
