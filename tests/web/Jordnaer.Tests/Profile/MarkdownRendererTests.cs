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
}
