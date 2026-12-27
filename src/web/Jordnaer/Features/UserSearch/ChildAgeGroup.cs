namespace Jordnaer.Features.UserSearch;

/// <summary>
/// The ages people choose between in the search. Choosing two selects everything between them.
/// </summary>
public sealed record ChildAgeGroup(int Minimum, int Maximum)
{
	public static readonly IReadOnlyList<ChildAgeGroup> All = [new(0, 2), new(3, 5), new(6, 9), new(10, 12), new(13, 17)];

	public bool IsWithin(int? minimum, int? maximum) => Minimum >= minimum && Maximum <= maximum;

	/// <summary>
	/// The new range after a click on this group. A third click starts over.
	/// </summary>
	public (int? Minimum, int? Maximum) Choose(int? minimum, int? maximum)
	{
		if (minimum == Minimum && maximum == Maximum)
		{
			return (null, null);
		}

		var isOneGroupChosen = All.Any(group => group.Minimum == minimum && group.Maximum == maximum);
		return isOneGroupChosen
			? (Math.Min(minimum!.Value, Minimum), Math.Max(maximum!.Value, Maximum))
			: (Minimum, Maximum);
	}
}
