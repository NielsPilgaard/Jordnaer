using FluentAssertions;
using Jordnaer.Features.HjemGroups;
using Xunit;

namespace Jordnaer.Tests.HjemGroups;

public class HjemloSiteParserTests
{
	// Trimmed from the server-rendered HTML of https://www.hjemlo.dk/lokalrepraesentanter
	private const string Html = """
		<nav><ul><li><div data-testid="linkElement" class="qMvpu5" role="button"><div class="EWeavx"><div class=""><p class="wGxoBM" id="comp-kvcrmmmp0label">Lokalafdelinger</p></div></div></div>
		<ul><li><a data-testid="linkElement" href="https://www.hjemlo.dk/lokalafdelinger" target="_self" class="" tabindex="-1">Lokalafdelinger</a></li>
		<li><a data-testid="linkElement" href="https://www.hjemlo.dk/ny-lokalafdeling-landing-page" target="_self" class="" tabindex="-1">Opret NY lokalafdeling</a></li>
		<li><a data-testid="linkElement" href="https://www.hjemlo.dk/holstebro" target="_self" class="" tabindex="-1">Holstebro</a></li>
		<li><a data-testid="linkElement" href="https://www.hjemlo.dk/naestved" target="_self" class="" tabindex="-1">N&#xE6;stved</a></li>
		<li><a data-testid="linkElement" href="https://www.hjemlo.dk/opret-lokalt-medlemskab" target="_self" class="" tabindex="-1">Opret lokalt medlemskab</a></li></ul></li>
		<li><a data-testid="linkElement" href="https://www.hjemlo.dk/vidensbank" target="_self">Vidensbank</a></li></ul></nav>
		<ul><li class="wixui-anchor-menu__item"><a data-testid="linkElement" href="https://www.hjemlo.dk/lokalrepraesentanter" class="o9F3G7"><svg class="L9scDi" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10"></circle></svg><span class="QFgEJD"><span class="kL4xNk">Faxe</span></span></a></li>
		<li class="wixui-anchor-menu__item"><a data-testid="linkElement" href="https://www.hjemlo.dk/lokalrepraesentanter" class="o9F3G7"><span class="QFgEJD"><span class="kL4xNk">Rødovre</span></span></a></li>
		<li class="wixui-anchor-menu__item"><a data-testid="linkElement" href="https://www.hjemlo.dk/lokalrepraesentanter" class="o9F3G7"><span class="QFgEJD"><span class="kL4xNk">Bliv lokalrepræsentant</span></span></a></li></ul>
		""";

	[Fact]
	public void ParseLokalafdelinger_ReturnsAreaLinksFromMenu()
	{
		var areas = HjemloSiteParser.ParseLokalafdelinger(Html);

		areas.Should().BeEquivalentTo(new[]
		{
			new HjemloSiteArea("Holstebro", HjemGroupType.Lokalafdeling, new Uri("https://www.hjemlo.dk/holstebro")),
			new HjemloSiteArea("Næstved", HjemGroupType.Lokalafdeling, new Uri("https://www.hjemlo.dk/naestved")),
		});
	}

	[Fact]
	public void ParseLokalrepresentanter_ReturnsAnchorMenuAreas()
	{
		var areas = HjemloSiteParser.ParseLokalrepresentanter(Html);

		areas.Select(area => area.Area).Should().Equal("Faxe", "Rødovre");
		areas.Should().OnlyContain(area => area.Type == HjemGroupType.Lokalrepresentant);
	}

	[Fact]
	public void Parse_ReturnsEmpty_WhenLayoutIsUnrecognised()
	{
		HjemloSiteParser.Parse("<html><body>Nothing here</body></html>").Should().BeEmpty();
	}

	[Fact]
	[Trait("Category", "SkipInCi")]
	public async Task Parse_LiveSite_FindsBothTypes()
	{
		using var client = new HttpClient();
		var html = await client.GetStringAsync(HjemloSiteParser.RepresentativesPageUrl);

		var areas = HjemloSiteParser.Parse(html);

		areas.Should().Contain(area => area.Type == HjemGroupType.Lokalafdeling);
		areas.Should().Contain(area => area.Type == HjemGroupType.Lokalrepresentant);
	}
}
