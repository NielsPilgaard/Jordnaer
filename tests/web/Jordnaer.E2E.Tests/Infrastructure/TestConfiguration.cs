using Microsoft.Extensions.Configuration;

namespace Jordnaer.E2E.Tests.Infrastructure;

public static class TestConfiguration
{
	private static readonly IConfiguration Configuration = new ConfigurationBuilder()
		.AddJsonFile("appsettings.json", optional: true)
		.AddEnvironmentVariables()
		.Build();

	private static readonly Lazy<PlaywrightOptions> LazyOptions = new(() =>
	{
		var options = new PlaywrightOptions();
		Configuration!.GetSection(PlaywrightOptions.SectionName).Bind(options);
		return options;
	});

	public static readonly PlaywrightOptions Values = LazyOptions.Value;
}

public class PlaywrightOptions
{
	public const string SectionName = "Playwright";

	public bool Headless { get; init; } = true;
	public string Browser { get; init; } = "Chromium";
	public string? Device { get; init; }
	public float SlowMo { get; init; } = 0;

	/// <summary>
	/// Runs the app from this Docker image, with production settings, instead of from the source code.
	/// </summary>
	public string? Image { get; init; }

	/// <summary>
	/// Tests a site that is already running. Only smoke tests run then.
	/// </summary>
	public string? BaseUrl { get; init; }
}
