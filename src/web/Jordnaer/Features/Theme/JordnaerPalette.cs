using MudBlazor;
using MudBlazor.Utilities;

namespace Jordnaer.Features.Theme;

public static class JordnaerTheme
{
	public static readonly MudTheme CustomTheme = new()
	{
		Typography = new Typography
		{
			Body1 = new Body1Typography
			{
				FontFamily = ["Open Sans Light", "Arial", "sans-serif"],
				FontSize = "1.25rem"
			},
			Body2 = new Body2Typography
			{
				FontFamily = ["Open Sans Light", "Arial", "sans-serif"],
				FontSize = "1.1rem"
			},
			Default = new DefaultTypography
			{
				FontFamily = ["Open Sans Light", "Arial", "sans-serif"],
				FontSize = "1rem"
			}
		},
		PaletteLight = new PaletteLight
		{
			Primary = JordnaerPalette.Calm.Value,
			Secondary = JordnaerPalette.MeetingLight.Value,
			Tertiary = JordnaerPalette.Play.Value,
			Info = JordnaerPalette.Meeting.Value,
			Success = JordnaerPalette.Success.Value,
			Warning = JordnaerPalette.Warning.Value,
			Error = JordnaerPalette.ErrorRed.Value,
			Dark = JordnaerPalette.Meeting.Value,
			TextPrimary = JordnaerPalette.Meeting.Value,
			TextSecondary = JordnaerPalette.MeetingLight.Value,
			Background = JordnaerPalette.White.Value,
			Surface = JordnaerPalette.White.Value,
			AppbarBackground = JordnaerPalette.Joy.Value,
			AppbarText = JordnaerPalette.Meeting.Value,

			// Text on filled buttons, chips and alerts
			PrimaryContrastText = JordnaerPalette.White.Value,
			SecondaryContrastText = JordnaerPalette.White.Value,
			TertiaryContrastText = JordnaerPalette.Meeting.Value,
			InfoContrastText = JordnaerPalette.White.Value,
			SuccessContrastText = JordnaerPalette.White.Value,
			WarningContrastText = JordnaerPalette.White.Value,
			ErrorContrastText = JordnaerPalette.White.Value
		}
	};
}

public static class JordnaerPalette
{
	/// <summary>
	/// Yellow (GLÆDE). Surfaces and highlights, with <see cref="Meeting"/> text on top. Never used as text.
	/// </summary>
	public static readonly MudColor Joy = "#F5B335";

	/// <summary>
	/// Green (RO). Main buttons and links.
	/// </summary>
	public static readonly MudColor Calm = "#2F7D5B";

	/// <summary>
	/// A lighter <see cref="Calm"/>. Category labels.
	/// </summary>
	public static readonly MudColor CalmLight = "#E0F0E7";

	/// <summary>
	/// Navy (MØDE). Body text.
	/// </summary>
	public static readonly MudColor Meeting = "#22384F";

	/// <summary>
	/// Softer navy. Labels, captions and other secondary text.
	/// </summary>
	public static readonly MudColor MeetingLight = "#4F6175";

	/// <summary>
	/// Brick red (MØDE red). Headings, quotes and payoffs.
	/// </summary>
	public static readonly MudColor Accent = "#A93A21";

	/// <summary>
	/// A lighter <see cref="Accent"/>. Category labels.
	/// </summary>
	public static readonly MudColor AccentLight = "#F9E4DD";

	/// <summary>
	/// Cream (OMSORG). Bands and highlighted boxes.
	/// </summary>
	public static readonly MudColor Care = "#FFF1D2";

	/// <summary>
	/// A lighter <see cref="Care"/> for larger areas and long-form text.
	/// </summary>
	public static readonly MudColor CareLight = "#FFF8E8";

	/// <summary>
	/// Light blue (LEG). Surfaces and chips, with <see cref="Meeting"/> text on top. Never used as text.
	/// </summary>
	public static readonly MudColor Play = "#7CC4E8";

	/// <summary>
	/// A lighter <see cref="Play"/> for larger areas.
	/// </summary>
	public static readonly MudColor PlayLight = "#E3F3FB";

	/// <summary>
	/// Success messages. A different green than <see cref="Calm"/>, so a message never looks like a button.
	/// </summary>
	public static readonly MudColor Success = "#3F7D20";

	/// <summary>
	/// Warnings.
	/// </summary>
	public static readonly MudColor Warning = "#B45309";

	/// <summary>
	/// Errors, required field markers and destructive actions.
	/// </summary>
	public static readonly MudColor ErrorRed = "#c0392b";

	public static readonly MudColor White = "#FFFFFF";
}
