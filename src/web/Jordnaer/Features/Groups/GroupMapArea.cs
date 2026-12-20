using Jordnaer.Shared;

namespace Jordnaer.Features.Groups;

/// <summary>
/// What the map on the group page shows.
/// </summary>
/// <param name="IsExact">False when the map only shows the area around the postcode.</param>
public record GroupMapArea(double Latitude, double Longitude, bool IsExact)
{
	/// <summary>
	/// Only members may see the exact position of a group that has an address.
	/// </summary>
	public static GroupMapArea? For(GroupSlim group, bool isMember)
	{
		var hasAddress = !string.IsNullOrEmpty(group.Address);

		var (latitude, longitude) = hasAddress && !isMember
			? (group.ZipCodeLatitude, group.ZipCodeLongitude)
			: (group.Latitude, group.Longitude);

		return latitude is null || longitude is null
			? null
			: new GroupMapArea(latitude.Value, longitude.Value, hasAddress && isMember);
	}
}
