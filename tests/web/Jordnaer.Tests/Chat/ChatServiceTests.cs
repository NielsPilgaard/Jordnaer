using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Chat;
using Jordnaer.Features.Notifications;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.Chat;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class ChatServiceTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	private static readonly DateTime _now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

	private readonly string _userId = Guid.NewGuid().ToString();
	private readonly string _otherId = Guid.NewGuid().ToString();

	[Fact]
	public async Task GetChatsAsync_ReturnsTheNewestMessageOfEachChat()
	{
		// Arrange
		var chatId = await AddChatAsync(_now.AddDays(-1),
			(_userId, "Newest", _now),
			(_otherId, "Oldest", _now.AddHours(-2)),
			(_otherId, "Middle", _now.AddHours(-1)));

		// Act
		var chats = await CreateService().GetChatsAsync(_userId);

		// Assert
		var chat = chats.Should().ContainSingle().Subject;
		chat.Id.Should().Be(chatId);
		chat.LastMessage!.Text.Should().Be("Newest");
		chat.LastMessage.SenderId.Should().Be(_userId);
		chat.LastMessage.SentUtc.Should().Be(_now);
	}

	[Fact]
	public async Task GetChatsAsync_HasNoLastMessage_WhenNobodyHasWritten()
	{
		// Arrange
		await AddChatAsync(_now);

		// Act
		var chats = await CreateService().GetChatsAsync(_userId);

		// Assert
		chats.Should().ContainSingle().Which.LastMessage.Should().BeNull();
	}

	[Fact]
	public async Task GetChatsAsync_ReturnsTheChatWithTheNewestMessageFirst()
	{
		// Arrange
		var oldest = await AddChatAsync(_now.AddDays(-1), (_otherId, "Hej", _now.AddHours(-2)));
		var newest = await AddChatAsync(_now.AddDays(-3), (_otherId, "Hej", _now));
		var withoutMessages = await AddChatAsync(_now.AddHours(-1));

		// Act
		var chats = await CreateService().GetChatsAsync(_userId);

		// Assert
		chats.Select(chat => chat.Id).Should().Equal(newest, withoutMessages, oldest);
	}

	[Fact]
	public async Task GetChatsAsync_LeavesOutChatsTheUserIsNotIn()
	{
		// Arrange
		await AddChatAsync(_now, (_otherId, "Private", _now));

		// Act
		var chats = await CreateService().GetChatsAsync(Guid.NewGuid().ToString());

		// Assert
		chats.Should().BeEmpty();
	}

	private ChatService CreateService()
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync().ReturnsForAnyArgs(_ => sqlServerContainer.CreateContext());

		return new ChatService(contextFactory,
			Substitute.For<IPublishEndpoint>(),
			Substitute.For<INotificationService>(),
			NullLogger<ChatService>.Instance);
	}

	private async Task<Guid> AddChatAsync(DateTime startedUtc, params (string SenderId, string Text, DateTime SentUtc)[] messages)
	{
		await using var context = sqlServerContainer.CreateContext();
		foreach (var userId in new[] { _userId, _otherId })
		{
			if (!await context.UserProfiles.AnyAsync(user => user.Id == userId))
			{
				context.UserProfiles.Add(new UserProfile { Id = userId });
			}
		}

		var chatId = Guid.NewGuid();
		context.Chats.Add(new Jordnaer.Shared.Chat
		{
			Id = chatId,
			StartedUtc = startedUtc,
			// Not always the time of the last message, so it must not decide the order
			LastMessageSentUtc = startedUtc,
			Messages = [.. messages.Select(message => new ChatMessage
			{
				Id = Guid.NewGuid(),
				SenderId = message.SenderId,
				Text = message.Text,
				SentUtc = message.SentUtc
			})]
		});
		context.UserChats.AddRange(
			new UserChat { ChatId = chatId, UserProfileId = _userId },
			new UserChat { ChatId = chatId, UserProfileId = _otherId });
		await context.SaveChangesAsync();

		return chatId;
	}
}
