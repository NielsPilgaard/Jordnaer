using System.Net;
using System.Text.RegularExpressions;

namespace Jordnaer.Features.HjemGroups;

/// <summary>
/// An area HJEM is present in, as listed on hjemlo.dk.
/// </summary>
public sealed record HjemloSiteArea(string Area, HjemGroupType Type, Uri WebsiteUrl);

/// <summary>
/// Reads HJEM's lokalafdelinger and lokalrepræsentanter from the server-rendered HTML of hjemlo.dk/lokalrepraesentanter.
/// The page holds both: the site menu links every lokalafdeling page, and the page's anchor menu lists every rep area.
/// </summary>
public static partial class HjemloSiteParser
{
	public static readonly Uri RepresentativesPageUrl = new("https://www.hjemlo.dk/lokalrepraesentanter");

	private const string LokalafdelingerMenuLabel = ">Lokalafdelinger</p>";

	public static IReadOnlyList<HjemloSiteArea> Parse(string html) =>
		[.. ParseLokalafdelinger(html), .. ParseLokalrepresentanter(html)];

	public static IReadOnlyList<HjemloSiteArea> ParseLokalafdelinger(string html)
	{
		var start = html.IndexOf(LokalafdelingerMenuLabel, StringComparison.Ordinal);
		if (start < 0)
		{
			return [];
		}

		var end = html.IndexOf("</ul>", start, StringComparison.Ordinal);
		var submenu = end < 0 ? html[start..] : html[start..end];

		return MenuLinkRegex().Matches(submenu)
			.Select(match => (Url: match.Groups["url"].Value, Text: CleanText(match.Groups["text"].Value)))
			// Skips "Lokalafdelinger", "Opret NY lokalafdeling" and "Opret lokalt medlemskab"
			.Where(link => link.Text.Length > 0 && !link.Text.Contains("lokal", StringComparison.OrdinalIgnoreCase))
			.DistinctBy(link => link.Text, StringComparer.OrdinalIgnoreCase)
			.Select(link => new HjemloSiteArea(link.Text, HjemGroupType.Lokalafdeling, new Uri(link.Url)))
			.ToList();
	}

	public static IReadOnlyList<HjemloSiteArea> ParseLokalrepresentanter(string html) =>
		AnchorMenuItemRegex().Matches(html)
			.Select(match => CleanText(match.Groups["content"].Value))
			// Skips "Bliv lokalrepræsentant"
			.Where(text => text.Length > 0 && !text.Contains("lokal", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Select(area => new HjemloSiteArea(area, HjemGroupType.Lokalrepresentant, RepresentativesPageUrl))
			.ToList();

	private static string CleanText(string html) =>
		WhitespaceRegex().Replace(WebUtility.HtmlDecode(TagRegex().Replace(html, " ")), " ").Trim();

	[GeneratedRegex("""<a\b[^>]*href="(?<url>https://www\.hjemlo\.dk/[^"#?]+)"[^>]*>(?<text>[^<]*)</a>""")]
	private static partial Regex MenuLinkRegex();

	[GeneratedRegex("""<li\b[^>]*class="[^"]*wixui-anchor-menu__item[^"]*"[^>]*>(?<content>.*?)</li>""", RegexOptions.Singleline)]
	private static partial Regex AnchorMenuItemRegex();

	[GeneratedRegex("<[^>]+>")]
	private static partial Regex TagRegex();

	[GeneratedRegex(@"\s+")]
	private static partial Regex WhitespaceRegex();
}
