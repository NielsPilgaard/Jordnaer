using FluentAssertions;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests;

[Trait("Category", "UnitTest")]
public class LocationTextTests
{
	[Theory]
	[InlineData(8240, "Risskov", "8240 Risskov")]
	[InlineData(8240, null, "8240")]
	[InlineData(null, "Risskov", "Risskov")]
	[InlineData(null, "", null)]
	[InlineData(null, null, null)]
	public void For_ReturnsWhatIsKnown(int? zipCode, string? city, string? expected) =>
		LocationText.For(zipCode, city).Should().Be(expected);
}
