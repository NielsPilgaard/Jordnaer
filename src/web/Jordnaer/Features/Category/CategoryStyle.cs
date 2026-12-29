using MudBlazor;

namespace Jordnaer.Features.Category;

/// <summary>
/// How a category looks everywhere it's shown. The names come from the database, so an unknown one looks like "Andet".
/// </summary>
public sealed record CategoryStyle(string Icon, string TintClass)
{
	private static readonly CategoryStyle Other = new(Icons.Material.Outlined.StarBorder, "tint-omsorg");

	// Also the order they're shown in
	private static readonly OrderedDictionary<string, CategoryStyle> Styles = new(StringComparer.OrdinalIgnoreCase)
	{
		["Hjemmeundervisning"] = new(Icons.Material.Outlined.MenuBook, "tint-leg"),
		["Hjemmepasning"] = new(Icons.Material.Outlined.FavoriteBorder, "tint-moede-red"),
		["Forældregruppe"] = new(Icons.Material.Outlined.Groups, "tint-ro"),
		["Legeaftale"] = new(Icons.Material.Outlined.SportsSoccer, "tint-omsorg"),
		["Privat Dagpleje"] = new(Icons.Material.Outlined.Home, "tint-omsorg"),
		["Sportsaktiviteter"] = new(Icons.Material.Outlined.Flag, "tint-leg"),
		["Andet"] = Other
	};

	public static CategoryStyle Get(string? category) =>
		category is not null && Styles.TryGetValue(category, out var style) ? style : Other;

	public static IEnumerable<string> Sort(IEnumerable<string> categories) =>
		categories.OrderBy(category => Styles.IndexOf(category) is var index and >= 0 ? index : int.MaxValue)
				  .ThenBy(category => category, StringComparer.CurrentCultureIgnoreCase);
}
