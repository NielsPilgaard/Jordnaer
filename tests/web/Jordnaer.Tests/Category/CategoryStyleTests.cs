using FluentAssertions;
using Jordnaer.Features.Category;
using Xunit;

namespace Jordnaer.Tests.Category;

public class CategoryStyleTests
{
	[Fact]
	public void Sort_PutsHomeFamiliesFirst_AndUnknownCategoriesLast()
	{
		string[] categories = ["Ukendt", "Andet", "Anden ukendt", "Legeaftale", "Hjemmepasning", "Hjemmeundervisning"];

		CategoryStyle.Sort(categories).Should()
			.Equal("Hjemmeundervisning", "Hjemmepasning", "Legeaftale", "Andet", "Anden ukendt", "Ukendt");
	}

	[Theory]
	[InlineData("Ukendt")]
	[InlineData("")]
	[InlineData(null)]
	public void Get_ReturnsTheLookOfAndet_ForUnknownCategories(string? category)
	{
		CategoryStyle.Get(category).Should().Be(CategoryStyle.Get("Andet"));
	}

	[Fact]
	public void Get_IgnoresCase()
	{
		CategoryStyle.Get("hjemmeundervisning").Should().Be(CategoryStyle.Get("Hjemmeundervisning"));
		CategoryStyle.Get("hjemmeundervisning").Should().NotBe(CategoryStyle.Get("Andet"));
	}
}
