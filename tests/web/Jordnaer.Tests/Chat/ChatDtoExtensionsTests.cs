using FluentAssertions;
using Jordnaer.Extensions;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Chat;

public class ChatDtoExtensionsTests
{
	[Theory]
	[InlineData("me", "Dig: Hej")]
	[InlineData("other", "Hej")]
	public void GetLastMessageText_MarksYourOwnMessages(string senderId, string expected)
	{
		var chat = new ChatDto
		{
			LastMessage = new ChatMessageDto { Id = Guid.NewGuid(), ChatId = Guid.NewGuid(), SenderId = senderId, Text = "Hej" }
		};

		chat.GetLastMessageText("me").Should().Be(expected);
	}

	[Fact]
	public void GetLastMessageText_SaysSo_WhenNobodyHasWritten() =>
		new ChatDto().GetLastMessageText("me").Should().Be("Ingen beskeder endnu");

	[Fact]
	public void GetProfileUrl_LinksToTheOtherPerson() =>
		new ChatDto { Recipients = [Person("me"), Person("line")] }.GetProfileUrl("me").Should().Be("/line");

	[Fact]
	public void GetProfileUrl_IsMissing_WhenTheOtherPersonHasNoUserName() =>
		new ChatDto { Recipients = [Person("me"), Person("line", userName: null)] }.GetProfileUrl("me").Should().BeNull();

	[Fact]
	public void GetProfileUrl_IsMissing_InAChatWithSeveralPeople() =>
		new ChatDto { Recipients = [Person("me"), Person("line"), Person("nadia")] }.GetProfileUrl("me").Should().BeNull();

	[Theory]
	[InlineData("line", "/line")]
	[InlineData("line hansen", "/line%20hansen")]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void GetProfileUrl_LinksToAPerson(string? userName, string? expected) =>
		Person("line", userName).GetProfileUrl().Should().Be(expected);

	[Fact]
	public void GroupConversation_IsNamedAfterTheOtherSide()
	{
		var chat = GroupChat();

		chat.GetDisplayName("nadia").Should().Be("Skovtroldene");
		chat.GetDisplayName("maja").Should().Be("nadia");
		chat.GetProfileUrl("nadia").Should().Be("/groups/Skovtroldene");
		chat.GetProfileUrl("maja").Should().Be("/nadia");
		chat.GetGroupDescription("nadia").Should().Be("Gruppens administratorer");
		chat.GetGroupDescription("maja").Should().Be("Skriver til Skovtroldene");
	}

	[Theory]
	[InlineData("maja hansen", "maja: Hej")]
	[InlineData("deleted", "Hej")]
	public void GetLastMessageText_SaysWhoWrote_InAGroupConversation(string senderId, string expected)
	{
		var chat = GroupChat();
		chat.LastMessage = new ChatMessageDto { Id = Guid.NewGuid(), ChatId = Guid.NewGuid(), SenderId = senderId, Text = "Hej" };

		chat.GetLastMessageText("nadia").Should().Be(expected);
	}

	[Fact]
	public void GetGroupDescription_IsMissing_InAPrivateChat() =>
		new ChatDto { Recipients = [Person("me"), Person("line")] }.GetGroupDescription("me").Should().BeNull();

	private static ChatDto GroupChat() => new()
	{
		Recipients = [Person("nadia"), Person("maja")],
		FormerRecipients = [Person("maja hansen")],
		Group = new ChatGroupDto { Id = Guid.NewGuid(), Name = "Skovtroldene", ContactId = "nadia" }
	};

	private static UserSlim Person(string id) => Person(id, id);

	private static UserSlim Person(string id, string? userName) => new()
	{
		Id = id,
		DisplayName = id,
		ProfilePictureUrl = "",
		UserName = userName
	};
}
