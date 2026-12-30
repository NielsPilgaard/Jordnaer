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
}
