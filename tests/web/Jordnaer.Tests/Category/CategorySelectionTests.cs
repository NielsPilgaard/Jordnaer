using FluentAssertions;
using Jordnaer.Features.Category;
using Xunit;

namespace Jordnaer.Tests.Category;

[Trait("Category", "UnitTest")]
public class CategorySelectionTests
{
	// The cache still has the old name of category 1
	private static readonly List<Jordnaer.Shared.Category> OutdatedCatalog = [Create(1, "Hjemmeskole"), Create(2, "Legegruppe")];
	private static readonly Jordnaer.Shared.Category Renamed = Create(1, "Hjemmeundervisning");

	[Fact]
	public void KeepsARenamedCategory_WhenTheSelectionIsUnchanged()
	{
		// Act
		var names = CategorySelection.GetSelectedNames(OutdatedCatalog, [Renamed]);
		var selected = CategorySelection.GetSelected(OutdatedCatalog, names, [Renamed]);

		// Assert
		names.Should().Equal("Hjemmeskole");
		selected.Select(x => x.Id).Should().Equal(1);
	}

	[Fact]
	public void RemovesADeselectedCategory_AndAddsASelectedOne()
	{
		// Act
		var selected = CategorySelection.GetSelected(OutdatedCatalog, ["Legegruppe"], [Renamed]);

		// Assert
		selected.Select(x => x.Id).Should().Equal(2);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void KeepsACategoryTheCatalogDoesNotHave(bool nothingSelected)
	{
		// Act
		var selected = CategorySelection.GetSelected(OutdatedCatalog, nothingSelected ? null : ["Legegruppe"],
			[Create(3, "Hjemmepasning")]);

		// Assert
		selected.Select(x => x.Id).Should().Equal(nothingSelected ? [3] : [2, 3]);
	}

	private static Jordnaer.Shared.Category Create(int id, string name) => new() { Id = id, Name = name };
}
