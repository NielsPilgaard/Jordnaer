using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

		await Expect(chatPage.GetMessage("Dette er en test meddelelse.").First).ToBeVisibleAsync();
		await Expect(chatPage.GetHeaderLink("User B")).ToHaveAttributeAsync("href", $"/{Uri.EscapeDataString(E2eWebApplicationFactory.UserBEmail)}");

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
	public async Task Chat_List_Shows_The_Newest_Message_First()
	{
		var older = $"Ældst {Guid.NewGuid():N}";
		var newer = $"Nyest {Guid.NewGuid():N}";
		var sent = $"Sendt {Guid.NewGuid():N}";
		var received = $"Modtaget {Guid.NewGuid():N}";
		// Newer than chats in other tests have been so far, so both start near the top
		var olderChatId = await AddChatAsync(older, DateTime.UtcNow.AddMinutes(-2));
		var newerChatId = await AddChatAsync(newer, DateTime.UtcNow.AddMinutes(-1));

		var page = await SetUpFixture.Context.NewPageAsync();
		// Phones hide the list while a chat is open
		await page.SetViewportSizeAsync(1280, 800);
		var chatPage = page.CreateChatPage();
		await chatPage.NavigateAsync(SetUpFixture.BaseUrl, $"/chat/{olderChatId}");
		await ExpectAboveAsync(chatPage.GetThread(newer), chatPage.GetThread(older));

		await chatPage.SendMessageAsync(sent);
		await Expect(chatPage.GetThread($"Dig: {sent}")).ToBeVisibleAsync();
		await ExpectAboveAsync(chatPage.GetThread(sent), chatPage.GetThread(newer));

		var otherPage = await SetUpFixture.ContextB.NewPageAsync();
		await otherPage.SetViewportSizeAsync(1280, 800);
		var otherChatPage = otherPage.CreateChatPage();
		await otherChatPage.NavigateAsync(SetUpFixture.BaseUrl, $"/chat/{newerChatId}");
		await otherChatPage.SendMessageAsync(received);
		await Expect(chatPage.GetThread(received)).ToContainTextAsync("Ulæst", new() { Timeout = 15_000 });
		await ExpectAboveAsync(chatPage.GetThread(received), chatPage.GetThread(sent));

		await chatPage.GetThread(received).ClickAsync();
		await Expect(chatPage.GetThread(received)).Not.ToContainTextAsync("Ulæst");

		await page.CloseAsync();
		await otherPage.CloseAsync();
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

	private static async Task ExpectAboveAsync(ILocator upper, ILocator lower)
	{
		var upperBox = await upper.BoundingBoxAsync();
		var lowerBox = await lower.BoundingBoxAsync();

		Assert.That(upperBox!.Y, Is.LessThan(lowerBox!.Y));
	}

	/// <summary>
	/// Adds a chat between user A, user B and a third person, where user B has written one message.
	/// Other tests write in the chats that only have user A and user B, so they never touch this one.
	/// </summary>
	private static async Task<Guid> AddChatAsync(string message, DateTime sentUtc)
	{
		await using var context = await SetUpFixture.Services
			.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync();
		var userA = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserAEmail);
		var userB = await context.UserProfiles.SingleAsync(user => user.UserName == E2eWebApplicationFactory.UserBEmail);

		var third = new UserProfile { Id = Guid.NewGuid().ToString(), FirstName = "Tredje", LastName = "Person" };
		context.UserProfiles.Add(third);

		var chatId = Guid.NewGuid();
		context.Chats.Add(new Chat
		{
			Id = chatId,
			StartedUtc = sentUtc,
			LastMessageSentUtc = sentUtc,
			Messages = [new ChatMessage { Id = Guid.NewGuid(), SenderId = userB.Id, Text = message, SentUtc = sentUtc }]
		});
		context.UserChats.AddRange(
			new UserChat { ChatId = chatId, UserProfileId = userA.Id },
			new UserChat { ChatId = chatId, UserProfileId = userB.Id },
			new UserChat { ChatId = chatId, UserProfileId = third.Id });
		await context.SaveChangesAsync();

		return chatId;
	}
}
