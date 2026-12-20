namespace Jordnaer.Shared;

public static class LocationText
{
	/// <summary>
	/// Returns "8240 Risskov", only one of them, or <c>null</c> when there is nothing to show.
	/// </summary>
	public static string? For(int? zipCode, string? city)
	{
		var hasCity = !string.IsNullOrWhiteSpace(city);

		return zipCode is null
			? hasCity ? city : null
			: hasCity ? $"{zipCode} {city}" : $"{zipCode}";
	}
}
