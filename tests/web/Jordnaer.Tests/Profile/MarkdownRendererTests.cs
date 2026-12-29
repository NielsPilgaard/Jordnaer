using FluentAssertions;
using Jordnaer.Features.Profile;
using Xunit;

namespace Jordnaer.Tests.Profile;

public class MarkdownRendererTests
{
	[Theory]
	[InlineData("[klik](javascript:alert(1))")]
	[InlineData("<a href=\"javascript:alert(1)\">klik</a>")]
	[InlineData("<img src=x onerror=alert(1)>")]
	[InlineData("<script>alert(1)</script>")]
	public void SanitizeAndRenderMarkupString_RemovesScripts(string markdown)
	{
		var html = MarkdownRenderer.SanitizeAndRenderMarkupString(markdown).Value;

		html.Should().NotContain("javascript:").And.NotContain("onerror").And.NotContain("<script");
	}

	[Theory]
	[InlineData("**hej**", "<strong>hej</strong>")]
	[InlineData("<p><strong>hej</strong></p>", "<strong>hej</strong>")]
	[InlineData("> citat", "<blockquote>")]
	[InlineData("[link](https://example.com)", "href=\"https://example.com\"")]
	public void SanitizeAndRenderMarkupString_KeepsFormatting(string markdown, string expected)
	{
		MarkdownRenderer.SanitizeAndRenderMarkupString(markdown).Value.Should().Contain(expected);
	}

	[Theory]
	[InlineData(null, null)]
	[InlineData("  ", null)]
	[InlineData("<p><br></p>", null)]
	[InlineData("Vi **leger** & [læser](https://example.com)", "Vi leger & læser")]
	[InlineData("<p>Første</p><p>Anden</p><script>alert(1)</script>", "Første Anden")]
	[InlineData("Vi hjemmeunderviser, og leger", "Vi hjemmeunderviser…")]
	[InlineData("Hjemmeundervisningsmateriale", "Hjemmeundervisningsm…")]
	public void ToPlainText_RemovesFormatting_AndCutsBetweenWords(string? markdown, string? expected) =>
		MarkdownRenderer.ToPlainText(markdown, maxLength: 21).Should().Be(expected);

	[Fact]
	public void ToPlainText_CountsTheEllipsis() =>
		MarkdownRenderer.ToPlainText(new string('a', 161), maxLength: 160).Should().HaveLength(160).And.EndWith("…");
}
