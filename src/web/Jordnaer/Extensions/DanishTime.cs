using System.Globalization;

namespace Jordnaer.Extensions;

/// <summary>
/// Shows times the way people in Denmark see them, no matter where the server is.
/// </summary>
public static class DanishTime
{
	private static readonly CultureInfo _danish = CultureInfo.GetCultureInfo("da-DK");

	public static readonly TimeZoneInfo TimeZone = GetTimeZone();

	public static DateTime ToDanishTime(this DateTime utc) =>
		TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);

	/// <summary>
	/// "9.24" today, "I går" yesterday and otherwise the date.
	/// </summary>
	public static string DisplayTimeOrDay(this DateTime utc, DateTime utcNow) =>
		utc.ToDanishTime().Date == utcNow.ToDanishTime().Date
			? utc.DisplayTime()
			: utc.DisplayDay(utcNow);

	/// <summary>
	/// "9.24"
	/// </summary>
	public static string DisplayTime(this DateTime utc) => utc.ToDanishTime().ToString("H.mm", _danish);

	/// <summary>
	/// "I dag", "I går", "22. dec." or, for another year, "22. dec. 2025".
	/// </summary>
	public static string DisplayDay(this DateTime utc, DateTime utcNow)
	{
		var day = utc.ToDanishTime().Date;
		var today = utcNow.ToDanishTime().Date;

		if (day == today)
		{
			return "I dag";
		}

		if (day == today.AddDays(-1))
		{
			return "I går";
		}

		return day.ToString(day.Year == today.Year ? "d. MMM" : "d. MMM yyyy", _danish);
	}

	private static TimeZoneInfo GetTimeZone()
	{
		if (TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Copenhagen", out var timeZone))
		{
			return timeZone;
		}

		return TimeZoneInfo.TryFindSystemTimeZoneById("Romance Standard Time", out timeZone)
			? timeZone
			: TimeZoneInfo.Utc;
	}
}
