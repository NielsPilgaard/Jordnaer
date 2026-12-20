namespace Jordnaer.Shared;

public static class GroupExtensions
{
    public static string? DisplayLocation(this GroupSlim groupDto) => LocationText.For(groupDto.ZipCode, groupDto.City);

    public static string ToMemberCountText(this int count) => count is 1 ? "1 medlem" : $"{count} medlemmer";
}
