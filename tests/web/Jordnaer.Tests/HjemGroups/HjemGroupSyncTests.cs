using FluentAssertions;
using Jordnaer.Features.HjemGroups;
using Jordnaer.Features.Search;
using Xunit;

namespace Jordnaer.Tests.HjemGroups;

public class HjemGroupSyncTests
{
	private static readonly Uri GenericUrl = new("https://www.hjemlo.dk");
	private static readonly ZipCodeService ZipCodes = new();

	private static HjemGroupAdminService.GeocodeResult? Geocode(string text)
	{
		var zipCode = ZipCodes.Find(text);
		return zipCode is null
			? null
			: new HjemGroupAdminService.GeocodeResult(zipCode.Name, zipCode.Number, zipCode.Latitude, zipCode.Longitude);
	}

	private static HjemGroupEntry Entry(string name, string city, int zipCode, HjemGroupType type) => new()
	{
		Name = name,
		City = city,
		ZipCode = zipCode,
		Latitude = 56,
		Longitude = 10,
		Type = type,
		WebsiteUrl = GenericUrl,
	};

	private static HjemloSiteArea Afdeling(string area) =>
		new(area, HjemGroupType.Lokalafdeling, new Uri($"https://www.hjemlo.dk/{area.ToLowerInvariant()}"));

	private static HjemloSiteArea Rep(string area) =>
		new(area, HjemGroupType.Lokalrepresentant, HjemloSiteParser.RepresentativesPageUrl);

	private static readonly List<HjemGroupEntry> Existing =
	[
		Entry("HJEM Midtvestjylland", "Holstebro", 7500, HjemGroupType.Lokalafdeling),
		Entry("Hjem Thy", "Thisted", 7700, HjemGroupType.Lokalafdeling),
		Entry("HJEM Viborg", "Viborg", 8800, HjemGroupType.Lokalafdeling),
		Entry("HJEM Gladsaxe Lokalrepræsentant", "Søborg", 2860, HjemGroupType.Lokalrepresentant),
		Entry("HJEM Næstved Lokalrepræsentant", "Næstved", 4700, HjemGroupType.Lokalrepresentant),
		Entry("HJEM Herlev Lokalrepræsentant", "Herlev", 2730, HjemGroupType.Lokalrepresentant),
	];

	[Fact]
	public void Compute_MatchesExistingEntries_ByAreaName_City_OrZipCode()
	{
		var site = new[] { Afdeling("Holstebro"), Afdeling("Thy"), Afdeling("Viborg"), Rep("Gladsaxe"), Rep("Næstved"), Rep("Herlev") };

		var result = HjemGroupSync.Compute(Existing, site, Geocode);

		result.AbortReason.Should().BeNull();
		result.HasChanges.Should().BeFalse();
		result.Entries.Should().Equal(Existing);
	}

	[Fact]
	public void Compute_PrefersExactAreaName_OverCityOfAnotherEntry()
	{
		List<HjemGroupEntry> existing =
		[
			Entry("HJEM Midtvestjylland", "Holstebro", 7500, HjemGroupType.Lokalafdeling),
			Entry("HJEM Holstebro", "Holstebro", 7500, HjemGroupType.Lokalafdeling),
			Entry("HJEM Herlev Lokalrepræsentant", "Herlev", 2730, HjemGroupType.Lokalrepresentant),
		];
		var site = new[] { Afdeling("Holstebro"), Afdeling("Midtvestjylland"), Rep("Herlev") };

		var result = HjemGroupSync.Compute(existing, site, Geocode);

		result.AbortReason.Should().BeNull();
		result.HasChanges.Should().BeFalse();
		result.Entries.Should().Equal(existing);
	}

	[Fact]
	public void Compute_AddsNewAreas_WithGeocodedLocation_AndKeepsSameAreaOfOtherType()
	{
		var site = new[]
		{
			Afdeling("Holstebro"), Afdeling("Thy"), Afdeling("Viborg"), Afdeling("Mors"), Afdeling("Næstved"),
			Rep("Gladsaxe"), Rep("Næstved"), Rep("Herlev"), Rep("Stevns"),
		};

		var result = HjemGroupSync.Compute(Existing, site, Geocode);

		result.HasChanges.Should().BeTrue();
		result.Removed.Should().BeEmpty();
		result.Added.Select(entry => (entry.Name, entry.ZipCode, entry.Type)).Should().BeEquivalentTo(new[]
		{
			("HJEM Mors", (int?)7900, HjemGroupType.Lokalafdeling),
			("HJEM Næstved", (int?)4700, HjemGroupType.Lokalafdeling),
			("HJEM Stevns Lokalrepræsentant", (int?)4660, HjemGroupType.Lokalrepresentant),
		});
		result.Added.Single(entry => entry.Name == "HJEM Mors").WebsiteUrl.Should().Be(new Uri("https://www.hjemlo.dk/mors"));
		result.Entries.Should().HaveCount(Existing.Count + 3);
	}

	[Fact]
	public void Compute_RemovesEntriesNoLongerOnSite()
	{
		var site = new[] { Afdeling("Holstebro"), Afdeling("Thy"), Rep("Gladsaxe"), Rep("Næstved"), Rep("Herlev") };

		var result = HjemGroupSync.Compute(Existing, site, Geocode);

		result.HasChanges.Should().BeTrue();
		result.Removed.Select(entry => entry.Name).Should().Equal("HJEM Viborg");
		result.Entries.Should().NotContain(entry => entry.Name == "HJEM Viborg");
	}

	[Fact]
	public void Compute_Aborts_WhenTooManyEntriesWouldBeRemoved()
	{
		var site = new[] { Afdeling("Holstebro"), Rep("Gladsaxe") };

		var result = HjemGroupSync.Compute(Existing, site, Geocode);

		result.AbortReason.Should().NotBeNull();
		result.HasChanges.Should().BeFalse();
		result.Entries.Should().Equal(Existing);
	}

	[Theory]
	[InlineData(HjemGroupType.Lokalafdeling)]
	[InlineData(HjemGroupType.Lokalrepresentant)]
	public void Compute_Aborts_WhenATypeIsMissingFromSite(HjemGroupType missingType)
	{
		var site = new[] { Afdeling("Holstebro"), Rep("Gladsaxe") }.Where(area => area.Type != missingType).ToList();

		var result = HjemGroupSync.Compute(Existing, site, Geocode);

		result.AbortReason.Should().NotBeNull();
		result.HasChanges.Should().BeFalse();
	}

	[Fact]
	public void Compute_ReportsUnresolvedAreas_WithoutAddingThem()
	{
		var site = new[] { Afdeling("Holstebro"), Afdeling("Thy"), Afdeling("Viborg"), Rep("Gladsaxe"), Rep("Næstved"), Rep("Herlev"), Rep("Atlantis") };

		var result = HjemGroupSync.Compute(Existing, site, _ => null);

		result.Unresolved.Select(area => area.Area).Should().Equal("Atlantis");
		result.HasChanges.Should().BeFalse();
	}

	[Fact]
	public void BuildSummaryHtml_ListsEveryFieldOfRemovedEntries()
	{
		var removed = Entry("HJEM Thy", "Thisted", 7700, HjemGroupType.Lokalafdeling) with
		{
			Latitude = 56.95,
			IconUrl = "https://example.com/icon.png",
		};
		var result = new HjemGroupSyncResult([], [], [removed], [], AbortReason: null);

		var html = HjemGroupSyncService.BuildSummaryHtml(result);

		html.Should().Contain("HJEM Thy (Lokalafdeling, 7700 Thisted, 56.95, 10, https://www.hjemlo.dk/, https://example.com/icon.png)");
	}

	[Theory]
	[InlineData("HJEM Gladsaxe Lokalrepræsentant", "Gladsaxe")]
	[InlineData("Hjem Thy", "Thy")]
	[InlineData("HJEM Midtvestjylland", "Midtvestjylland")]
	public void AreaFromName_StripsPrefixAndSuffix(string name, string expected) =>
		HjemGroupSync.AreaFromName(name).Should().Be(expected);
}
