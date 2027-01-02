using Jordnaer.Database;
using Jordnaer.E2E.Tests.Infrastructure;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System.Text.RegularExpressions;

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

	[TestCase(320, 568)]
	[TestCase(390, 844)]
	[TestCase(1280, 800)]
	public async Task Reading_Older_Messages_Is_Not_Interrupted_By_New_Ones(int width, int height)
	{
		var first = $"Først {Guid.NewGuid():N}";
		var chatId = await AddChatAsync($"Sidst {Guid.NewGuid():N}", DateTime.UtcNow.AddMinutes(-1), first, olderMessages: 30);

		var page = await SetUpFixture.Context.NewPageAsync();
		await page.SetViewportSizeAsync(width, height);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		await Expect(chatPage.GetMessage(first)).Not.ToBeInViewportAsync();

		await chatPage.GetMessage(first).ScrollIntoViewIfNeededAsync();
		await Expect(chatPage.GetMessage(first)).ToBeInViewportAsync();
		await Expect(chatPage.GetHeader("Person")).ToBeInViewportAsync(new() { Ratio = 1 });
		await Expect(chatPage.GetMessageInput()).ToBeInViewportAsync(new() { Ratio = 1 });
		await Expect(chatPage.NewMessagesButton).ToBeHiddenAsync();
		var position = await chatPage.Messages.EvaluateAsync<double>("log => log.scrollTop");

		var otherPage = await SetUpFixture.ContextB.NewPageAsync();
		var otherChatPage = otherPage.CreateChatPage();
		await otherChatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		var received = $"Modtaget {Guid.NewGuid():N}";
		await otherChatPage.SendMessageAsync(received);

		await Expect(chatPage.NewMessagesButton).ToBeVisibleAsync(new() { Timeout = 15_000 });
		await Expect(chatPage.GetMessage(received)).Not.ToBeInViewportAsync();
		Assert.That(await chatPage.Messages.EvaluateAsync<double>("log => log.scrollTop"), Is.EqualTo(position));

		await chatPage.NewMessagesButton.ClickAsync();
		await Expect(chatPage.GetMessage(received)).ToBeInViewportAsync(new() { Ratio = 1 });
		await Expect(chatPage.NewMessagesButton).ToBeHiddenAsync();

		// At the bottom, the next one is followed
		var followed = $"Fulgt {Guid.NewGuid():N}";
		await otherChatPage.SendMessageAsync(followed);
		await Expect(chatPage.GetMessage(followed)).ToBeInViewportAsync(new() { Ratio = 1, Timeout = 15_000 });

		// Sending also goes to the bottom
		await chatPage.GetMessage(first).ScrollIntoViewIfNeededAsync();
		var sent = $"Sendt {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(sent);
		await Expect(chatPage.GetMessage(sent)).ToBeInViewportAsync(new() { Ratio = 1 });

		await page.CloseAsync();
		await otherPage.CloseAsync();
	}

	[Test]
	public async Task Message_Field_Works_With_The_Keyboard()
	{
		var message = $"Hej {Guid.NewGuid():N}";
		var chatId = await AddChatAsync(message, DateTime.UtcNow);
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();
		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);

		await chatPage.GetThread(message).PressAsync("Enter");
		await Expect(page).ToHaveURLAsync(new Regex($"/chat/{chatId}$"));
		await Expect(chatPage.GetMessageInput()).ToBeFocusedAsync();

		var oneLine = (await chatPage.GetMessageInput().BoundingBoxAsync())!.Height;
		await page.Keyboard.TypeAsync("Første linje");
		await page.Keyboard.PressAsync("Shift+Enter");
		await page.Keyboard.TypeAsync("Anden linje");
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync("Første linje\nAnden linje");
		var twoLines = (await chatPage.GetMessageInput().BoundingBoxAsync())!.Height;
		Assert.That(twoLines, Is.GreaterThan(oneLine));

		await page.Keyboard.PressAsync("Enter");
		await Expect(chatPage.GetMessage("Første linje")).ToHaveTextAsync("Første linje\nAnden linje");
		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();
		await Expect(chatPage.GetMessageInput()).ToBeFocusedAsync();
		Assert.That((await chatPage.GetMessageInput().BoundingBoxAsync())!.Height, Is.EqualTo(oneLine));

		// An iPhone reports Shift without a key being held, when its keyboard is about to write a capital letter
		await page.Keyboard.TypeAsync("Hej! ");
		await chatPage.GetMessageInput().DispatchEventAsync("keydown", new { key = "Enter", shiftKey = true });
		await Expect(chatPage.GetMessage("Hej!")).ToBeVisibleAsync();
		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Phones_Show_Either_The_List_Or_A_Chat()
	{
		var message = $"Hej {Guid.NewGuid():N}";
		var chatId = await AddChatAsync(message, DateTime.UtcNow);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.SetViewportSizeAsync(390, 844);
		var chatPage = page.CreateChatPage();

		// Opened by a link: back leads to the list
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		await Expect(chatPage.GetThread(message)).ToBeHiddenAsync();
		await chatPage.BackButton.ClickAsync();
		await Expect(chatPage.GetThread(message)).ToBeVisibleAsync();
		await Expect(chatPage.GetMessageInput()).ToBeHiddenAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/chat$"));

		// The phone's own back button does the same
		await chatPage.GetThread(message).ClickAsync();
		await Expect(chatPage.GetMessageInput()).ToBeVisibleAsync();
		await Expect(page).ToHaveURLAsync(new Regex($"/chat/{chatId}$"));
		await page.GoBackAsync();
		await Expect(chatPage.GetThread(message)).ToBeVisibleAsync();
		await page.GoForwardAsync();
		await Expect(chatPage.GetMessage(message)).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Newest_Message_Stays_In_View_When_The_Messages_Get_Taller()
	{
		var message = $"Hej {Guid.NewGuid():N}";
		var chatId = await AddChatAsync(message, DateTime.UtcNow, olderMessages: 30);
		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		await Expect(chatPage.GetMessage(message)).ToBeInViewportAsync(new() { Ratio = 1 });

		// As when the font arrives after the messages
		await chatPage.GetMessage(message).EvaluateAsync("bubble => bubble.style.marginTop = '300px'");

		await Expect(chatPage.GetMessage(message)).ToBeInViewportAsync(new() { Ratio = 1 });
		await page.CloseAsync();
	}

	[Test]
	public async Task Keyboard_On_A_Phone_Does_Not_Cover_The_Message_Field()
	{
		var message = $"Hej {Guid.NewGuid():N}";
		var chatId = await AddChatAsync(message, DateTime.UtcNow, olderMessages: 30);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.SetViewportSizeAsync(390, 844);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		await Expect(chatPage.GetMessage(message)).ToBeInViewportAsync(new() { Ratio = 1 });

		// Playwright has no keyboard on the screen, so report what an iPhone does: the page is moved up and less is visible
		await page.EvaluateAsync("""
			() => {
				Object.defineProperty(visualViewport, 'offsetTop', { value: 60 });
				Object.defineProperty(visualViewport, 'height', { value: 440 });
				visualViewport.dispatchEvent(new Event('resize'));
			}
			""");

		await Expect(chatPage.GetHeader("Person")).ToBeInViewportAsync(new() { Ratio = 1 });
		var header = (await chatPage.GetHeader("Person").BoundingBoxAsync())!;
		var field = (await chatPage.GetMessageInput().BoundingBoxAsync())!;
		var newest = (await chatPage.GetMessage(message).BoundingBoxAsync())!;
		Assert.Multiple(() =>
		{
			Assert.That(header.Y, Is.GreaterThanOrEqualTo(60));
			Assert.That(field.Y + field.Height, Is.LessThanOrEqualTo(500));
			Assert.That(newest.Y + newest.Height, Is.LessThanOrEqualTo(field.Y));
		});

		await page.CloseAsync();
	}

	[Test]
	public async Task Keyboard_On_A_Phone_Held_Sideways_Leaves_Room_For_The_Message_Field()
	{
		var chatId = await AddChatAsync($"Hej {Guid.NewGuid():N}", DateTime.UtcNow, olderMessages: 30);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.SetViewportSizeAsync(914, 300);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);
		await Expect(chatPage.GetHeader("Person")).ToBeInViewportAsync(new() { Ratio = 1 });
		// It would take all the room that is left
		await page.AddStyleTagAsync(new() { Content = ".cookie-notice { display: none !important }" });

		// What Chrome on a Pixel 6 leaves above the keyboard
		await page.EvaluateAsync("""
			() => {
				Object.defineProperty(visualViewport, 'height', { value: 68 });
				visualViewport.dispatchEvent(new Event('resize'));
			}
			""");
		await chatPage.GetMessageInput().FillAsync("Første linje\nAnden linje\nTredje linje");

		await Expect(chatPage.GetHeader("Person")).ToBeHiddenAsync();
		await Expect(chatPage.Messages).Not.ToBeInViewportAsync(new() { Ratio = 0.7f });
		var field = (await chatPage.GetMessageInput().BoundingBoxAsync())!;
		Assert.Multiple(() =>
		{
			Assert.That(field.Y, Is.GreaterThanOrEqualTo(0));
			Assert.That(field.Y + field.Height, Is.LessThanOrEqualTo(68));
			Assert.That(field.Height, Is.GreaterThanOrEqualTo(48));
		});

		await chatPage.NotSentWarning.EvaluateAsync("warning => warning.hidden = false");
		await Expect(chatPage.NotSentWarning).ToBeVisibleAsync();
		var warning = (await chatPage.NotSentWarning.BoundingBoxAsync())!;
		field = (await chatPage.GetMessageInput().BoundingBoxAsync())!;
		Assert.Multiple(() =>
		{
			Assert.That(warning.Y, Is.GreaterThanOrEqualTo(0));
			Assert.That(warning.Y + warning.Height, Is.LessThanOrEqualTo(68));
			Assert.That(warning.X, Is.GreaterThanOrEqualTo(field.X + field.Width));
		});

		await page.CloseAsync();
	}

	/// <summary>
	/// Playwright's offline mode leaves an open WebSocket alone, so this lets a test cut Blazor's connection.
	/// </summary>
	private const string ControlConnection = """
		window.WebSocket = class extends WebSocket {
			constructor(...args) {
				super(...args);
				window.connection = this;
			}
		};
		""";

	[Test]
	public async Task Text_Is_Kept_When_The_Connection_Is_Down()
	{
		var chatId = await AddChatAsync($"Hej {Guid.NewGuid():N}", DateTime.UtcNow);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.AddInitScriptAsync(ControlConnection);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);

		await page.RouteAsync(new Regex("/_blazor/negotiate"), route => route.AbortAsync());
		await page.EvaluateAsync("connection.close()");
		var text = $"Uden forbindelse {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(text);
		await Expect(chatPage.NotSentWarning).ToBeVisibleAsync();
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync(text);

		await page.UnrouteAsync(new Regex("/_blazor/negotiate"));
		await Expect(chatPage.NotSentWarning).ToBeHiddenAsync(new() { Timeout = 20_000 });
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync(text);
		await chatPage.GetMessageInput().PressAsync("Enter");
		await Expect(chatPage.GetMessage(text)).ToHaveCountAsync(1);
		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Text_Comes_Back_When_The_Connection_Is_Lost_While_Sending()
	{
		var chatId = await AddChatAsync($"Hej {Guid.NewGuid():N}", DateTime.UtcNow);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.AddInitScriptAsync(ControlConnection);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);

		// The phone is out of range, but doesn't know yet
		await page.EvaluateAsync("connection.send = () => { }");
		var text = $"Uden forbindelse {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(text);
		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();

		await page.RouteAsync(new Regex("/_blazor/negotiate"), route => route.AbortAsync());
		await page.EvaluateAsync("connection.close()");
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync(text);
		await Expect(chatPage.NotSentWarning).ToBeVisibleAsync();

		await page.CloseAsync();
	}

	[Test]
	public async Task Message_Is_Not_Sent_Twice_When_Only_The_Confirmation_Is_Lost()
	{
		var chatId = await AddChatAsync($"Hej {Guid.NewGuid():N}", DateTime.UtcNow);
		var page = await SetUpFixture.Context.NewPageAsync();
		await page.AddInitScriptAsync(ControlConnection);
		var chatPage = page.CreateChatPage();
		await chatPage.OpenChatAsync(SetUpFixture.BaseUrl, chatId);

		await page.EvaluateAsync("connection.onmessage = () => { }");
		var text = $"Uden svar {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(text);
		await using var context = await CreateDbContextAsync();
		await WaitForAsync(() => context.ChatMessages.AnyAsync(message => message.ChatId == chatId && message.Text == text));

		await page.EvaluateAsync("connection.close()");
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync(text);
		await Expect(chatPage.NotSentWarning).ToBeHiddenAsync(new() { Timeout = 20_000 });
		await chatPage.GetMessageInput().PressAsync("Enter");
		await Expect(chatPage.GetMessageInput()).ToBeEmptyAsync();

		// A second copy would be stored before this one
		var next = $"Næste {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(next);
		await WaitForAsync(() => context.ChatMessages.AnyAsync(message => message.ChatId == chatId && message.Text == next));
		await Expect(chatPage.GetMessage(text)).ToHaveCountAsync(1);
		Assert.That(await context.ChatMessages.CountAsync(message => message.ChatId == chatId && message.Text == text), Is.EqualTo(1));

		await page.CloseAsync();
	}

	[Test]
	public async Task New_Chat_Can_Be_Started_After_The_First_Message_Failed()
	{
		var name = $"Ny{Guid.NewGuid():N}";
		await using var context = await CreateDbContextAsync();
		context.UserProfiles.Add(new UserProfile { Id = Guid.NewGuid().ToString(), UserName = name, FirstName = name, LastName = "Person" });
		await context.SaveChangesAsync();

		var page = await SetUpFixture.Context.NewPageAsync();
		var chatPage = page.CreateChatPage();
		await chatPage.NavigateAsync(SetUpFixture.BaseUrl);
		await chatPage.SearchForUserAsync(name);
		await chatPage.SelectUserFromSearchResultsAsync(name);
		await Expect(page).ToHaveURLAsync(new Regex("/chat/.+"));

		// A chat that already exists can't be started
		var chatId = Guid.Parse(page.Url.Split('/')[^1]);
		context.Chats.Add(new Chat { Id = chatId, StartedUtc = DateTime.UtcNow, LastMessageSentUtc = DateTime.UtcNow });
		await context.SaveChangesAsync();
		var text = $"Hej {Guid.NewGuid():N}";
		await chatPage.SendMessageAsync(text);
		await Expect(page.GetByText("Beskeden blev ikke sendt")).ToBeVisibleAsync();
		await Expect(chatPage.GetMessageInput()).ToHaveValueAsync(text);
		await Expect(chatPage.GetMessage(text)).ToHaveCountAsync(0);

		await context.Chats.Where(chat => chat.Id == chatId).ExecuteDeleteAsync();
		await chatPage.GetMessageInput().PressAsync("Enter");
		await Expect(chatPage.GetMessage(text)).ToHaveCountAsync(1);
		await WaitForAsync(() => context.ChatMessages.AnyAsync(message => message.ChatId == chatId && message.Text == text));

		await page.CloseAsync();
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

	private static Task<JordnaerDbContext> CreateDbContextAsync() => SetUpFixture.Services
		.GetRequiredService<IDbContextFactory<JordnaerDbContext>>().CreateDbContextAsync();

	private static async Task WaitForAsync(Func<Task<bool>> isTrue)
	{
		for (var attempt = 0; attempt < 60; attempt++)
		{
			if (await isTrue())
			{
				return;
			}

			await Task.Delay(250);
		}

		Assert.Fail("Nothing happened within 15 seconds");
	}

	/// <summary>
	/// Adds a chat between user A, user B and a third person, where user B has written the last message.
	/// Other tests write in the chats that only have user A and user B, so they never touch this one.
	/// </summary>
	private static async Task<Guid> AddChatAsync(string message, DateTime sentUtc, string firstMessage = "Første besked", int olderMessages = 0)
	{
		await using var context = await CreateDbContextAsync();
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
			Messages =
			[
				.. Enumerable.Range(0, olderMessages).Select(number => new ChatMessage
				{
					Id = Guid.NewGuid(),
					SenderId = number % 2 is 0 ? userA.Id : userB.Id,
					Text = number is 0 ? firstMessage : $"Besked {number}",
					SentUtc = sentUtc.AddHours(number - olderMessages)
				}),
				new ChatMessage { Id = Guid.NewGuid(), SenderId = userB.Id, Text = message, SentUtc = sentUtc }
			]
		});
		context.UserChats.AddRange(
			new UserChat { ChatId = chatId, UserProfileId = userA.Id },
			new UserChat { ChatId = chatId, UserProfileId = userB.Id },
			new UserChat { ChatId = chatId, UserProfileId = third.Id });
		await context.SaveChangesAsync();

		return chatId;
	}
}
