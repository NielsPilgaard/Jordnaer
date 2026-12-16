namespace Jordnaer.Features.HjemGroups;

public sealed record HjemGroupSyncResult(
	List<HjemGroupEntry> Entries,
	IReadOnlyList<HjemGroupEntry> Added,
	IReadOnlyList<HjemGroupEntry> Removed,
	IReadOnlyList<HjemloSiteArea> Unresolved,
	string? AbortReason)
{
	public bool HasChanges => AbortReason is null && (Added.Count > 0 || Removed.Count > 0);
}

/// <summary>
/// Pure rules for syncing our HJEM group list with the areas listed on hjemlo.dk.
/// Existing entries are kept as they are (names and coordinates may have been edited by hand);
/// areas new on the site are added, and entries no longer on the site are removed.
/// </summary>
public static class HjemGroupSync
{
	/// <summary>
	/// Areas on hjemlo.dk that are municipalities or regions rather than towns, mapped to the zip code to place them at.
	/// </summary>
	private static readonly Dictionary<string, string> AreaZipCodes = new(StringComparer.OrdinalIgnoreCase)
	{
		["Gladsaxe"] = "2860",
		["Mariagerfjord"] = "9550",
		["Midtvestjylland"] = "7500",
		["Mors"] = "7900",
		["Randers"] = "8900",
		["Stevns"] = "4660",
		["Thy"] = "7700",
	};

	private const string RepresentativeSuffix = "Lokalrepræsentant";

	public static HjemGroupSyncResult Compute(
		IReadOnlyList<HjemGroupEntry> existing,
		IReadOnlyList<HjemloSiteArea> siteAreas,
		Func<string, HjemGroupAdminService.GeocodeResult?> geocode)
	{
		var abortReason = CheckSiteAreas(siteAreas);
		if (abortReason is not null)
		{
			return new HjemGroupSyncResult([.. existing], [], [], [], abortReason);
		}

		var matched = new HashSet<HjemGroupEntry>(ReferenceEqualityComparer.Instance);
		var added = new List<HjemGroupEntry>();
		var unresolved = new List<HjemloSiteArea>();

		// Exact area names first, so a city fallback never takes an entry that another area names exactly.
		var remaining = new List<HjemloSiteArea>();
		foreach (var siteArea in siteAreas)
		{
			var match = FindUnmatched(existing, matched, siteArea.Type,
				entry => string.Equals(AreaFromName(entry.Name), siteArea.Area, StringComparison.OrdinalIgnoreCase));
			if (match is not null)
			{
				matched.Add(match);
			}
			else
			{
				remaining.Add(siteArea);
			}
		}

		foreach (var siteArea in remaining)
		{
			var match = FindUnmatched(existing, matched, siteArea.Type,
				entry => string.Equals(entry.City?.Trim(), siteArea.Area, StringComparison.OrdinalIgnoreCase));
			if (match is not null)
			{
				matched.Add(match);
				continue;
			}

			var location = Geocode(siteArea.Area, geocode);
			if (location is null)
			{
				unresolved.Add(siteArea);
				continue;
			}

			match = FindUnmatched(existing, matched, siteArea.Type, entry => entry.ZipCode == location.ZipCode);
			if (match is not null)
			{
				matched.Add(match);
				continue;
			}

			added.Add(CreateEntry(siteArea, location));
		}

		var removed = existing.Where(entry => !matched.Contains(entry)).ToList();

		// A site redesign can make the parser miss areas: removing many at once is more likely a broken scrape than real.
		var maxRemovals = Math.Max(2, existing.Count / 3);
		if (removed.Count > maxRemovals)
		{
			return new HjemGroupSyncResult([.. existing], added, removed, unresolved,
				$"{removed.Count} of {existing.Count} entries would be removed, more than the limit of {maxRemovals}.");
		}

		var entries = existing.Where(matched.Contains).Concat(added).ToList();

		return new HjemGroupSyncResult(entries, added, removed, unresolved, AbortReason: null);
	}

	private static string? CheckSiteAreas(IReadOnlyList<HjemloSiteArea> siteAreas)
	{
		if (siteAreas.All(area => area.Type != HjemGroupType.Lokalafdeling))
		{
			return "No lokalafdelinger found on hjemlo.dk; the page layout may have changed.";
		}

		if (siteAreas.All(area => area.Type != HjemGroupType.Lokalrepresentant))
		{
			return "No lokalrepræsentanter found on hjemlo.dk; the page layout may have changed.";
		}

		return null;
	}

	private static HjemGroupEntry? FindUnmatched(
		IReadOnlyList<HjemGroupEntry> existing,
		HashSet<HjemGroupEntry> matched,
		HjemGroupType type,
		Func<HjemGroupEntry, bool> predicate) =>
		existing.FirstOrDefault(entry => entry.Type == type && !matched.Contains(entry) && predicate(entry));

	/// <summary>
	/// "HJEM Gladsaxe Lokalrepræsentant" and "HJEM Gladsaxe" both give "Gladsaxe".
	/// </summary>
	internal static string AreaFromName(string name)
	{
		var area = name.Trim();

		if (area.StartsWith("HJEM ", StringComparison.OrdinalIgnoreCase))
		{
			area = area[5..];
		}

		if (area.EndsWith(RepresentativeSuffix, StringComparison.OrdinalIgnoreCase))
		{
			area = area[..^RepresentativeSuffix.Length];
		}

		return area.Trim();
	}

	private static HjemGroupAdminService.GeocodeResult? Geocode(
		string area,
		Func<string, HjemGroupAdminService.GeocodeResult?> geocode) =>
		geocode(AreaZipCodes.GetValueOrDefault(area, area));

	private static HjemGroupEntry CreateEntry(HjemloSiteArea siteArea, HjemGroupAdminService.GeocodeResult location) => new()
	{
		Name = siteArea.Type == HjemGroupType.Lokalafdeling
			? $"HJEM {siteArea.Area}"
			: $"HJEM {siteArea.Area} {RepresentativeSuffix}",
		WebsiteUrl = siteArea.WebsiteUrl,
		City = location.City,
		ZipCode = location.ZipCode,
		Latitude = location.Latitude,
		Longitude = location.Longitude,
		Type = siteArea.Type,
	};
}
