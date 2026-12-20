using FluentAssertions;
using Jordnaer.Features.Groups;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Groups;

[Trait("Category", "UnitTest")]
public class GroupMapAreaTests
{
	private static GroupSlim CreateGroup(string? address) => new()
	{
		Name = "Legegruppe",
		ShortDescription = "Vi leger",
		Description = null,
		Categories = [],
		Address = address,
		Latitude = 56.1,
		Longitude = 10.1,
		ZipCodeLatitude = 56.2,
		ZipCodeLongitude = 10.2
	};

	[Fact]
	public void Member_SeesTheExactAddress() =>
		GroupMapArea.For(CreateGroup("Legepladsvej 1"), isMember: true)
					.Should().Be(new GroupMapArea(56.1, 10.1, IsExact: true));

	[Fact]
	public void NonMember_SeesOnlyThePostcodeArea() =>
		GroupMapArea.For(CreateGroup("Legepladsvej 1"), isMember: false)
					.Should().Be(new GroupMapArea(56.2, 10.2, IsExact: false));

	[Fact]
	public void NonMember_SeesNoMap_WhenThePostcodeAreaIsUnknown()
	{
		var group = CreateGroup("Legepladsvej 1");
		group.ZipCodeLatitude = null;

		GroupMapArea.For(group, isMember: false).Should().BeNull();
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void GroupWithoutAddress_ShowsThePostcodeArea(bool isMember) =>
		GroupMapArea.For(CreateGroup(address: null), isMember)
					.Should().Be(new GroupMapArea(56.1, 10.1, IsExact: false));
}
