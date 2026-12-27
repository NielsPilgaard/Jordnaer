namespace Jordnaer.Shared;

public record PostSearchFilter
{
	public string? Contents { get; set; }
	public string[]? Categories { get; set; } = [];

	/// <summary>
	/// Only show posts within this many kilometers of the <see cref="Location"/>. Without it, posts from everywhere are shown.
	/// </summary>
	public int? WithinRadiusKilometers { get; set; }

	/// <summary>
	/// A zip code, e.g. "8000 Aarhus C".
	/// </summary>
	public string? Location { get; set; }

	public int PageNumber { get; set; } = 1;
	public int PageSize { get; set; } = 10;
}
