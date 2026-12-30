using Jordnaer.Components;
using MudBlazor;

namespace Jordnaer.Extensions;

public static class DialogServiceExtensions
{
	/// <summary>
	/// Asks before something that is hard to undo, such as deleting, leaving or closing.
	/// </summary>
	/// <param name="dialogService"></param>
	/// <param name="title">A short question, such as "Slet opslaget?".</param>
	/// <param name="text">What happens if they say yes.</param>
	/// <param name="yesText">What the button does, such as "Slet opslag". Not just "Ja".</param>
	/// <returns>False if they cancel or close the dialog.</returns>
	public static async Task<bool> ConfirmAsync(this IDialogService dialogService, string title, string text, string yesText)
	{
		var parameters = new DialogParameters<ConfirmDialog>
		{
			{ dialog => dialog.Title, title },
			{ dialog => dialog.Text, text },
			{ dialog => dialog.YesText, yesText }
		};

		var reference = await dialogService.ShowAsync<ConfirmDialog>(title, parameters,
			new DialogOptions { MaxWidth = MaxWidth.ExtraSmall, FullWidth = true });

		return await reference.Result is { Canceled: false };
	}
}
