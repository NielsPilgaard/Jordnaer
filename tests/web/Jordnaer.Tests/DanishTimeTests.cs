using FluentAssertions;
using Jordnaer.Extensions;
using Xunit;

namespace Jordnaer.Tests;

public class DanishTimeTests
{
	// 00.30 on 30 December in Denmark
	private static readonly DateTime _now = new(2026, 12, 29, 23, 30, 0, DateTimeKind.Utc);

	[Theory]
	[InlineData("2026-12-29T23:05:00", "0.05")]
	[InlineData("2026-12-29T22:59:00", "I går")]
	[InlineData("2026-12-28T23:00:00", "I går")]
	[InlineData("2026-12-28T22:59:00", "28. dec.")]
	[InlineData("2025-12-22T12:00:00", "22. dec. 2025")]
	public void DisplayTimeOrDay_ChangesDayAtMidnightInDenmark(string utc, string expected) =>
		DateTime.Parse(utc).DisplayTimeOrDay(_now).Should().Be(expected);

	[Fact]
	public void DisplayDay_SaysToday() => _now.DisplayDay(_now).Should().Be("I dag");

	[Theory]
	[InlineData("2026-01-15T08:24:00", "9.24")]
	[InlineData("2026-07-15T08:24:00", "10.24")]
	public void DisplayTime_FollowsSummerTime(string utc, string expected) =>
		DateTime.Parse(utc).DisplayTime().Should().Be(expected);
}
