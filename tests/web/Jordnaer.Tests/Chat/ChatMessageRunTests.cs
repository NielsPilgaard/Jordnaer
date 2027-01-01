using FluentAssertions;
using Jordnaer.Features.Chat;
using Jordnaer.Shared;
using Xunit;

namespace Jordnaer.Tests.Chat;

public class ChatMessageRunTests
{
	private static readonly DateTime _noon = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

	[Fact]
	public void Create_GroupsMessagesFromTheSamePerson_WithinFiveMinutes()
	{
		var runs = ChatMessageRun.Create([Message("a", _noon), Message("a", _noon.AddMinutes(3)), Message("a", _noon.AddMinutes(5))]);

		runs.Should().ContainSingle().Which.Messages.Should().HaveCount(3);
	}

	[Fact]
	public void Create_StartsOver_FiveMinutesAfterTheFirstMessage()
	{
		var runs = ChatMessageRun.Create([Message("a", _noon), Message("a", _noon.AddMinutes(4)), Message("a", _noon.AddMinutes(6))]);

		runs.Select(run => run.Messages.Count).Should().Equal(2, 1);
	}

	[Fact]
	public void Create_StartsOver_WhenSomeoneElseWrites()
	{
		var runs = ChatMessageRun.Create([Message("a", _noon), Message("b", _noon), Message("a", _noon)]);

		runs.Select(run => run.SenderId).Should().Equal("a", "b", "a");
		runs.Select(run => run.StartsDay).Should().Equal(true, false, false);
	}

	[Fact]
	public void Create_StartsANewDay_AtMidnightInDenmark()
	{
		// 23.59 and 00.01 in Denmark, and the same date in UTC
		var beforeMidnight = new DateTime(2026, 12, 30, 22, 59, 0, DateTimeKind.Utc);

		var runs = ChatMessageRun.Create([Message("a", beforeMidnight), Message("a", beforeMidnight.AddMinutes(2))]);

		runs.Select(run => run.StartsDay).Should().Equal(true, true);
	}

	[Fact]
	public void Create_ReturnsNothing_WhenThereAreNoMessages() => ChatMessageRun.Create([]).Should().BeEmpty();

	private static ChatMessageDto Message(string senderId, DateTime sentUtc) => new()
	{
		Id = Guid.NewGuid(),
		ChatId = Guid.NewGuid(),
		SenderId = senderId,
		Text = "Hej",
		SentUtc = sentUtc
	};
}
