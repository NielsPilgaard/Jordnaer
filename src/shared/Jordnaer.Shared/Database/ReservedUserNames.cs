using System.ComponentModel.DataAnnotations;

namespace Jordnaer.Shared;

/// <summary>
/// Profiles live at "/{userName}", so a username must not be the start of another page's address.
/// </summary>
public static class ReservedUserNames
{
	private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase) { "invite" };

	public static bool Contains(string userName) => Names.Contains(userName.Trim());
}

public sealed class NotReservedUserNameAttribute : ValidationAttribute
{
	public override bool IsValid(object? value) => value is not string userName || !ReservedUserNames.Contains(userName);
}
