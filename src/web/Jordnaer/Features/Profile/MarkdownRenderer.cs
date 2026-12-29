using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Ganss.Xss;
using Markdig;
using Microsoft.AspNetCore.Components;

namespace Jordnaer.Features.Profile;

public static partial class MarkdownRenderer
{
	private static readonly Lazy<HtmlSanitizer> _sanitizer = new(() => new HtmlSanitizer());
	internal static readonly HtmlSanitizer Sanitizer = _sanitizer.Value;

	internal static readonly MarkupString EmptyMarkupString = new(string.Empty);

	public static string Sanitize(string markdown) => Sanitizer.Sanitize(markdown);

	public static MarkupString SanitizeAndRenderMarkupString(string? markdown)
	{
		if (string.IsNullOrWhiteSpace(markdown))
		{
			return EmptyMarkupString;
		}

		// Sanitize last, as Markdown links can turn into unsafe HTML
		var html = Markdown.ToHtml(markdown);
		return new MarkupString(Sanitize(html));
	}

	/// <summary>
	/// The text without formatting, cut between two words when it's longer than <paramref name="maxLength"/>.
	/// Returns null when there is no text.
	/// </summary>
	public static string? ToPlainText(string? markdown, int maxLength)
	{
		if (string.IsNullOrWhiteSpace(markdown))
		{
			return null;
		}

		// Without this, the last word of a paragraph and the first of the next become one
		var html = EndOfBlock().Replace(Sanitize(Markdown.ToHtml(markdown)), "$0 ");
		var text = Whitespace().Replace(new HtmlParser().ParseDocument(html).Body!.TextContent, " ").Trim();
		if (text.Length <= maxLength)
		{
			return text.Length is 0 ? null : text;
		}

		// The ellipsis counts too
		var end = text.LastIndexOf(' ', maxLength - 1);
		return $"{text[..(end > 0 ? end : maxLength - 1)].TrimEnd(' ', ',', '.')}…";
	}

	[GeneratedRegex("</(p|div|li|h[1-6]|blockquote)>|<br[^>]*>")]
	private static partial Regex EndOfBlock();

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}
