using System.Globalization;

namespace Jordnaer.Shared;

public static class GroupExtensions
{
    private static readonly CultureInfo Danish = CultureInfo.GetCultureInfo("da-DK");

    public static string? DisplayLocation(this GroupSlim groupDto) => LocationText.For(groupDto.ZipCode, groupDto.City);

    public static string? DisplayDistance(this GroupSlim group) => group.DistanceKilometers switch
    {
        null => null,
        0 => "Samme postnummer",
        < 1 => "Under 1 km",
        < 10 and var distance => $"{distance.ToString("0.#", Danish)} km",
        { } distance => $"{distance.ToString("0", Danish)} km"
    };

    public static string ToGroupCountText(this int count) => count is 1 ? "1 gruppe" : $"{count} grupper";

    public static string ToMemberCountText(this int count) => count is 1 ? "1 medlem" : $"{count} medlemmer";
}
