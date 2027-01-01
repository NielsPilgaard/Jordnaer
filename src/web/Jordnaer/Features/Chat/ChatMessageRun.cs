using Jordnaer.Extensions;
using Jordnaer.Shared;

namespace Jordnaer.Features.Chat;

/// <summary>
/// Messages from the same person, sent so close together that they share a picture and a time.
/// </summary>
/// <param name="StartsDay">Whether a new day begins here, so the date belongs above it.</param>
public record ChatMessageRun(string SenderId, bool StartsDay, List<ChatMessageDto> Messages)
{
	private static readonly TimeSpan _maxLength = TimeSpan.FromMinutes(5);

	public DateTime StartedUtc => Messages[0].SentUtc;

	/// <param name="messages">Oldest first.</param>
	public static List<ChatMessageRun> Create(IEnumerable<ChatMessageDto> messages)
	{
		var runs = new List<ChatMessageRun>();
		foreach (var message in messages)
		{
			var current = runs.LastOrDefault();
			var startsDay = current?.StartedUtc.ToDanishTime().Date != message.SentUtc.ToDanishTime().Date;

			if (current is null
				|| startsDay
				|| current.SenderId != message.SenderId
				// Measured from the first message, or a long row of messages would only show the time of the last
				|| message.SentUtc - current.StartedUtc > _maxLength)
			{
				runs.Add(new ChatMessageRun(message.SenderId, startsDay, [message]));
			}
			else
			{
				current.Messages.Add(message);
			}
		}

		return runs;
	}
}
