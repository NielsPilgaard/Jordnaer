namespace Jordnaer.Shared;

public class UserDto
{
	public required string Id { get; set; }
	public string? UserName { get; set; }
	public string? FirstName { get; set; }
	public string? LastName { get; set; }
	public int? ZipCode { get; set; }
	public string? City { get; set; }
	public required string ProfilePictureUrl { get; set; }

	/// <summary>
	/// The start of the user's description, without formatting.
	/// </summary>
	public string? ShortDescription { get; set; }

	public List<string> Categories { get; set; } = [];
	public List<ChildDto> Children { get; set; } = [];

	public string? DisplayName => FirstName is not null
		? $"{FirstName} {LastName}"
		: LastName;
}
