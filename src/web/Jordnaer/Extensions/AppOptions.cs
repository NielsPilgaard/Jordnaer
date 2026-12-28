using System.ComponentModel.DataAnnotations;

namespace Jordnaer.Extensions;

public sealed class AppOptions
{
	public const string SectionName = "App";

	[Url]
	public string BaseUrl { get; set; } = "https://mini-moeder.dk";

	/// <summary>
	/// Public key for the Kupro feedback button. The button is left out when this is empty.
	/// </summary>
	public string? FeedbackKey { get; set; }
}
