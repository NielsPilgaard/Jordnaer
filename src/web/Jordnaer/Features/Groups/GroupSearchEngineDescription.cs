using Jordnaer.Shared;

namespace Jordnaer.Features.Groups;

public static class GroupSearchEngineDescription
{
	/// <summary>
	/// What search engines and shared links show about a group: its short description, town and number of members.
	/// </summary>
	public static string For(GroupSlim group)
	{
		var facts = "Gruppe";
		if (!string.IsNullOrWhiteSpace(group.City))
		{
			facts += $" i {group.City.Trim()}";
		}

		if (group.MemberCount > 0)
		{
			facts += $" med {group.MemberCount.ToMemberCountText()}";
		}

		facts += " på Mini Møder.";

		var description = group.ShortDescription.Trim();
		if (description.Length is 0)
		{
			return facts;
		}

		return description[^1] is '.' or '!' or '?' ? $"{description} {facts}" : $"{description}. {facts}";
	}
}
