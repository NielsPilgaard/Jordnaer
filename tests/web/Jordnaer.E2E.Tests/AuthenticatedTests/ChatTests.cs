using Jordnaer.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Jordnaer.E2E.Tests.AuthenticatedTests;

[Parallelizable(ParallelScope.All)]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[TestFixture]
[Category(nameof(TestCategory.UI))]
[Category(nameof(TestCategory.Authenticated))]
public class ChatTests : PlaywrightTest
{
	[Test]
	public async Task Chat_Search_Should_Return_User_B_When_Searching()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();

		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);
		await chatPage.SearchForUserAsync("User B");

		await Expect(chatPage.GetSearchResult("User B")).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Chat_Should_Be_Able_To_Send_Messages()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();

		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);
		await chatPage.SearchForUserAsync("User B");
		await chatPage.SelectUserFromSearchResultsAsync("User B");

		await chatPage.SendMessageAsync("Dette er en test meddelelse.");

		await Expect(chatPage.GetMessage("Dette er en test meddelelse.")).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Chat_Should_Clear_The_Input_After_Message_Is_Sent()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();

		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);
		await chatPage.SearchForUserAsync("User B");
		await chatPage.SelectUserFromSearchResultsAsync("User B");

		await chatPage.SendMessageAsync("Dette er en test meddelelse.");

		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Message_Arrives_While_The_Recipient_Has_The_Chat_Open()
	{
		var firstMessage = $"Hej {Guid.NewGuid():N}";
		var secondMessage = $"Hej igen {Guid.NewGuid():N}";
		var senderPage = await SetUpFixture.Context.NewPageAsync();
		var sender = senderPage.CreateChatPage();
		await sender.NavigateAsync(SetUpFixture.BaseUrl);
		await sender.SearchForUserAsync("User B");
		await sender.SelectUserFromSearchResultsAsync("User B");
		await sender.SendMessageAsync(firstMessage);
		await Expect(sender.MessageSentMark).ToBeVisibleAsync();

		var recipientPage = await SetUpFixture.ContextB.NewPageAsync();
		var recipient = recipientPage.CreateChatPage();
		// Other tests may have started more chats between the same users
		await recipient.NavigateAsync(SetUpFixture.BaseUrl, new Uri(senderPage.Url).AbsolutePath);
		await Expect(recipient.GetMessage(firstMessage)).ToBeVisibleAsync();
		await sender.SendMessageAsync(secondMessage);

		await Expect(recipient.GetMessage(secondMessage)).ToBeVisibleAsync(new() { Timeout = 15_000 });

		await senderPage.CloseAsync();
		await recipientPage.CloseAsync();
	}

	[Test]
	public async Task Chat_Should_Hide_Footers()
	{
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();

		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);

		await Expect(chatPage.GetFooterLink("Kontakt")).ToBeHiddenAsync();

		await page.CloseAsync();
	}
}
