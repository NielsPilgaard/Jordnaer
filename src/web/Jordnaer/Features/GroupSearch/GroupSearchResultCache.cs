using Jordnaer.Shared;

namespace Jordnaer.Features.GroupSearch;

public class GroupSearchResultCache
{
	public GroupSearchFilter? SearchFilter { get; set; }
	public GroupSearchResult? SearchResult { get; set; }
	public MapState? MapState { get; set; }

	public void Clear()
	{
		SearchFilter = null;
		SearchResult = null;
		MapState = null;
	}
}

public class MapState
{
	/// <summary>
	/// The zip code that was chosen when the visitor left the map.
	/// </summary>
	public string? ZipCode { get; set; }
	public double ViewLatitude { get; set; }
	public double ViewLongitude { get; set; }
	public int Zoom { get; set; }
}