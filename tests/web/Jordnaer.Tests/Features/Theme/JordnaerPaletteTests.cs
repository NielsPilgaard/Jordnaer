using FluentAssertions;
using Jordnaer.Extensions;
using Jordnaer.Features.Theme;
using MudBlazor.Utilities;
using Xunit;

namespace Jordnaer.Tests.Features.Theme;

public class JordnaerPaletteTests
{
	private const double WcagAaNormalText = 4.5;

	public static TheoryData<string, string, string> TextPairs()
	{
		var theme = JordnaerTheme.CustomTheme.PaletteLight;
		var pairs = new TheoryData<string, string, string>();

		Add("Primary button", theme.PrimaryContrastText, theme.Primary);
		Add("Secondary button", theme.SecondaryContrastText, theme.Secondary);
		Add("Tertiary button", theme.TertiaryContrastText, theme.Tertiary);
		Add("Info button", theme.InfoContrastText, theme.Info);
		Add("Success button", theme.SuccessContrastText, theme.Success);
		Add("Warning button", theme.WarningContrastText, theme.Warning);
		Add("Error button", theme.ErrorContrastText, theme.Error);
		Add("Dark button", theme.DarkContrastText, theme.Dark);
		Add("App bar", theme.AppbarText, theme.AppbarBackground);

		foreach (var (surfaceName, surface) in new[]
				 {
					 ("background", theme.Background),
					 ("surface", theme.Surface),
					 ("grey background", theme.BackgroundGray),
					 (nameof(JordnaerPalette.CareLight), JordnaerPalette.CareLight)
				 })
		{
			Add($"TextPrimary on {surfaceName}", theme.TextPrimary, surface);
			Add($"TextSecondary on {surfaceName}", theme.TextSecondary, surface);
			Add($"Primary on {surfaceName}", theme.Primary, surface);
			Add($"Secondary on {surfaceName}", theme.Secondary, surface);
			Add($"Info on {surfaceName}", theme.Info, surface);
			Add($"Success on {surfaceName}", theme.Success, surface);
			Add($"Warning on {surfaceName}", theme.Warning, surface);
			Add($"Error on {surfaceName}", theme.Error, surface);
			Add($"Accent on {surfaceName}", JordnaerPalette.Accent, surface);
		}

		Add("Meeting on Joy", JordnaerPalette.Meeting, JordnaerPalette.Joy);
		Add("Meeting on Care", JordnaerPalette.Meeting, JordnaerPalette.Care);
		Add("Meeting on Play", JordnaerPalette.Meeting, JordnaerPalette.Play);
		Add("Meeting on PlayLight", JordnaerPalette.Meeting, JordnaerPalette.PlayLight);
		Add("Meeting on CalmLight", JordnaerPalette.Meeting, JordnaerPalette.CalmLight);
		Add("Meeting on AccentLight", JordnaerPalette.Meeting, JordnaerPalette.AccentLight);
		Add("Accent on Care", JordnaerPalette.Accent, JordnaerPalette.Care);
		Add("Accent on PlayLight", JordnaerPalette.Accent, JordnaerPalette.PlayLight);

		return pairs;

		void Add(string name, MudColor text, MudColor background) => pairs.Add(name, text.ToHex(), background.ToHex());
	}

	[Theory]
	[MemberData(nameof(TextPairs))]
	public void Text_ShouldBeReadable_OnItsBackground(string name, string text, string background)
	{
		ContrastRatio(text, background).Should()
			.BeGreaterThanOrEqualTo(WcagAaNormalText, $"{name} uses {text} on {background}");
	}

	[Fact]
	public void StatusColors_ShouldDifferFromTheMainButton()
	{
		var theme = JordnaerTheme.CustomTheme.PaletteLight;

		new[] { theme.Primary, theme.Success, theme.Warning, theme.Error }
			.Select(x => x.ToHex())
			.Should().OnlyHaveUniqueItems();
	}

	[Fact]
	public void CssVariables_ShouldMatchThePalette()
	{
		var css = File.ReadAllText(FindVariablesCss());

		css.Should().ContainEquivalentOf($"--color-glaede: {JordnaerPalette.Joy.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-ro: {JordnaerPalette.Calm.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-moede: {JordnaerPalette.Meeting.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-moede-red: {JordnaerPalette.Accent.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-omsorg: {JordnaerPalette.Care.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-leg: {JordnaerPalette.Play.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-leg-light: {JordnaerPalette.PlayLight.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-ro-light: {JordnaerPalette.CalmLight.ToHex()};");
		css.Should().ContainEquivalentOf($"--color-moede-red-light: {JordnaerPalette.AccentLight.ToHex()};");
	}

	private static string FindVariablesCss()
	{
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			var path = Path.Combine(directory.FullName, "src", "web", "Jordnaer", "wwwroot", "css", "variables.css");
			if (File.Exists(path))
			{
				return path;
			}
		}

		throw new FileNotFoundException("Could not find variables.css in any parent folder of the test output.");
	}

	private static double ContrastRatio(string first, string second)
	{
		var a = RelativeLuminance(first);
		var b = RelativeLuminance(second);

		return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
	}

	private static double RelativeLuminance(string hex)
	{
		var color = new MudColor(hex);

		return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);

		static double Channel(byte value)
		{
			var channel = value / 255d;
			return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
		}
	}
}
