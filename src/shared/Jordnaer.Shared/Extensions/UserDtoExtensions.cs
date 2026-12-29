namespace Jordnaer.Shared;

public static class UserDtoExtensions
{
    public static string? DisplayLocation(this UserDto userDto) => LocationText.For(userDto.ZipCode, userDto.City);

    public static string ToFamilyCountText(this int count) => count is 1 ? "1 familie" : $"{count} familier";
}
