using Jordnaer.Database;
using Jordnaer.Features.GroupSearch;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using ZiggyCreatures.Caching.Fusion;

namespace Jordnaer.Features.LandingPage;

/// <param name="Location">Zip code and city. Anyone can see this, so never the address.</param>
public record LandingPageGroup(string Name, string? PictureUrl, string? Location, string MemberCount);

/// <summary>
/// The landing page is static HTML, so it fetches the groups it shows from here.
/// </summary>
public static class LandingPageGroupsEndpoint
{
	internal const string Path = "/landing-page/groups";
	private const int MaxGroups = 3;

	public static void MapLandingPageGroups(this IEndpointRouteBuilder endpoints) =>
		endpoints.MapGet(Path, async (IFusionCache cache,
				IDbContextFactory<JordnaerDbContext> contextFactory,
				CancellationToken cancellationToken) =>
			await cache.GetOrSetAsync<List<LandingPageGroup>>(
				"LandingPage:groups",
				(_, token) => GetLargestGroupsAsync(contextFactory, token),
				tags: [GroupSearchService.CacheTag],
				token: cancellationToken))
			.ExcludeFromDescription();

	private static async Task<List<LandingPageGroup>> GetLargestGroupsAsync(
		IDbContextFactory<JordnaerDbContext> contextFactory,
		CancellationToken cancellationToken)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var groups = await context.Groups
								  .AsNoTracking()
								  .Select(group => new
								  {
									  group.Name,
									  group.ProfilePictureUrl,
									  group.ZipCode,
									  group.City,
									  group.CreatedUtc,
									  MemberCount = group.Memberships.Count(membership => membership.MembershipStatus == MembershipStatus.Active)
								  })
								  .OrderByDescending(group => group.MemberCount)
								  .ThenByDescending(group => group.CreatedUtc)
								  .Take(MaxGroups)
								  .ToListAsync(cancellationToken);

		return groups.ConvertAll(group => new LandingPageGroup(
			group.Name,
			group.ProfilePictureUrl,
			LocationText.For(group.ZipCode, group.City),
			group.MemberCount.ToMemberCountText()));
	}
}
