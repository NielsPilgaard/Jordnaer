using FluentAssertions;
using Jordnaer.Features.UserSearch;
using Xunit;

namespace Jordnaer.Tests.UserSearch;

[Trait("Category", "UnitTest")]
public class ChildAgeGroupTests
{
	private static readonly ChildAgeGroup SixToNine = ChildAgeGroup.All[2];

	[Theory]
	[InlineData(null, null, 6, 9)] // The first
	[InlineData(6, 9, null, null)] // The same again
	[InlineData(0, 2, 0, 9)] // A second, older one
	[InlineData(13, 17, 6, 17)] // A second, younger one
	[InlineData(0, 5, 6, 9)] // A third starts over
	public void Choose_SelectsEverythingBetweenTwoGroups(int? minimum, int? maximum, int? expectedMinimum, int? expectedMaximum) =>
		SixToNine.Choose(minimum, maximum).Should().Be((expectedMinimum, expectedMaximum));

	[Fact]
	public void AgeGroups_CoverEveryAgeOnce() =>
		ChildAgeGroup.All.SelectMany(group => Enumerable.Range(group.Minimum, group.Maximum - group.Minimum + 1))
					 .Should().Equal(Enumerable.Range(0, 18));
}
