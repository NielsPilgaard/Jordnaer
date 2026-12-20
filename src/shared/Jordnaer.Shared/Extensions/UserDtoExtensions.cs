namespace Jordnaer.Shared;

public static class UserDtoExtensions
{
    public static string? DisplayLocation(this UserDto userDto) => LocationText.For(userDto.ZipCode, userDto.City);
}
