namespace Jordnaer.Features.Category;

/// <summary>
/// Matches chosen categories by id. The cached catalog can hold an old name for up to 15 minutes after a category is
/// renamed, and matching on names would then remove the category on save.
/// </summary>
public static class CategorySelection
{
	/// <summary>The names of <paramref name="linked"/>, as <paramref name="catalog"/> spells them.</summary>
	public static string[] GetSelectedNames(IEnumerable<Shared.Category> catalog, IEnumerable<Shared.Category> linked)
	{
		var linkedIds = linked.Select(x => x.Id).ToHashSet();

		return catalog.Where(x => linkedIds.Contains(x.Id)).Select(x => x.Name).ToArray();
	}

	/// <summary>
	/// The categories to save. A linked category that <paramref name="catalog"/> doesn't have is kept, because it was never
	/// shown and so can't have been deselected.
	/// </summary>
	public static List<Shared.Category> GetSelected(IEnumerable<Shared.Category> catalog,
		IEnumerable<string>? selectedNames,
		IEnumerable<Shared.Category> linked)
	{
		var names = selectedNames?.ToHashSet() ?? [];
		var catalogIds = catalog.Select(x => x.Id).ToHashSet();

		return catalog.Where(x => names.Contains(x.Name))
					  .Concat(linked.Where(x => !catalogIds.Contains(x.Id)))
					  .ToList();
	}
}
