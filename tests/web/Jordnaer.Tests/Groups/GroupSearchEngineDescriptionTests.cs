using FluentAssertions;
using Jordnaer.Features.Groups;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "UnitTest")]
public class GroupSearchEngineDescriptionTests
{
	[Theory]
	[InlineData("Vi leger sammen.", "Risskov", 12, "Vi leger sammen. Gruppe i Risskov med 12 medlemmer på Mini Møder.")]
	[InlineData("Vi leger sammen", "Risskov", 1, "Vi leger sammen. Gruppe i Risskov med 1 medlem på Mini Møder.")]
	[InlineData("Kom og leg!", null, 0, "Kom og leg! Gruppe på Mini Møder.")]
	[InlineData(" ", "Risskov", 2, "Gruppe i Risskov med 2 medlemmer på Mini Møder.")]
	public void For_LeavesOutWhatIsMissing(string shortDescription, string? city, int memberCount, string expected)
	{
		var group = new GroupSlim
		{
			Name = "Legegruppe",
			ShortDescription = shortDescription,
			Description = null,
			City = city,
			MemberCount = memberCount,
			Categories = []
		};

		GroupSearchEngineDescription.For(group).Should().Be(expected);
	}
}
