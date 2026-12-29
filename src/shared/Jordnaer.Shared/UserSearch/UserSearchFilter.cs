using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Jordnaer.Shared;

public record UserSearchFilter
{
	public string? Name { get; set; }
	public string[]? Categories { get; set; } = [];

	/// <summary>
	/// Only show user results within this many kilometers of the <see cref="Location"/>.
	/// Without it, everyone is shown, nearest first.
	/// </summary>
	[Range(1, 200, ErrorMessage = "Afstand skal være mellem 1 og 200 km")]
	public int? WithinRadiusKilometers { get; set; }

	/// <summary>
	/// A zip code, e.g. "8000 Aarhus C".
	/// </summary>
	public string? Location { get; set; }

	[Range(0, 18, ErrorMessage = "Skal være mellem 0 og 18 år")]
	public int? MinimumChildAge { get; set; }
	[Range(0, 18, ErrorMessage = "Skal være mellem 0 og 18 år")]
	public int? MaximumChildAge { get; set; }
	public Gender? ChildGender { get; set; }

	public int PageNumber { get; set; } = 1;
	public int PageSize { get; set; } = 11;

	[SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode")]
	public override int GetHashCode()
	{
		unchecked // Allow arithmetic overflow, numbers will just "wrap around"
		{
			var hash = 17;

			hash = hash * 23 + (Name?.GetHashCode() ?? 0);
			hash = hash * 23 + (Categories != null ? Categories.Aggregate(0, (current, category) => current + category.GetHashCode()) : 0);
			hash = hash * 23 + WithinRadiusKilometers.GetHashCode();
			hash = hash * 23 + (Location?.GetHashCode() ?? 0);
			hash = hash * 23 + MinimumChildAge.GetHashCode();
			hash = hash * 23 + MaximumChildAge.GetHashCode();
			hash = hash * 23 + ChildGender.GetHashCode();

			return hash;
		}
	}

	public virtual bool Equals(UserSearchFilter? other)
	{
		return other is not null &&
			   Name == other.Name &&
			   ((Categories == null && other.Categories == null) ||
				(Categories != null && other.Categories != null && Categories.SequenceEqual(other.Categories))) &&
			   WithinRadiusKilometers == other.WithinRadiusKilometers &&
			   Location == other.Location &&
			   MinimumChildAge == other.MinimumChildAge &&
			   MaximumChildAge == other.MaximumChildAge &&
			   ChildGender == other.ChildGender;
	}
}
