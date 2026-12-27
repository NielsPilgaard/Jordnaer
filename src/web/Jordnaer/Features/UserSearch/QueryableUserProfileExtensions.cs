using Jordnaer.Features.Profile;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Features.UserSearch;

internal static class QueryableUserProfileExtensions
{
	// TODO: We can make this generic for posts, groups and users
	internal static async Task<(IQueryable<UserProfile> UserProfiles, bool AppliedOrdering)> ApplyLocationFilter(
		this IQueryable<UserProfile> users,
		UserSearchFilter filter,
		ILocationService locationService,
		CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrEmpty(filter.Location) ||
			await locationService.GetLocationFromZipCodeAsync(filter.Location, cancellationToken) is not { Location: var location })
		{
			return (users, false);
		}

		if (filter.WithinRadiusKilometers is null)
		{
			return (users.OrderBy(user => user.Location == null)
						 .ThenBy(user => user.Location!.Distance(location))
						 .ThenBy(user => user.CreatedUtc), true);
		}

		var radiusMeters = filter.WithinRadiusKilometers.Value * 1000;

		// Use SQL Server's built-in distance calculation with geography type
		var usersWithDistance = users.Where(p => p.Location != null && p.Location.IsWithinDistance(location, radiusMeters))
									  .OrderBy(u => u.Location!.Distance(location));

		return (usersWithDistance, true);
	}

	internal static IQueryable<UserProfile> ApplyCategoryFilter(this IQueryable<UserProfile> users,
		UserSearchFilter filter)
	{
		if (filter.Categories is null || filter.Categories.Length is 0)
		{
			return users;
		}

		// This ToList prevents a LINQ translation issue on Ubuntu
		var categories = filter.Categories.ToList();

		users = users.Where(user =>
								user.Categories.Any(category => categories.Contains(category.Name)));

		return users;
	}

	internal static IQueryable<UserProfile> ApplyNameFilter(this IQueryable<UserProfile> users, string? filter)
	{
		if (!string.IsNullOrWhiteSpace(filter))
		{
			users = users.Where(user => !string.IsNullOrEmpty(user.SearchableName) &&
										EF.Functions.Like(user.SearchableName, $"%{filter}%"));
		}

		return users;
	}

	/// <summary>
	/// One child has to match everything. Otherwise a family with children aged 2 and 13 would match 6-9.
	/// </summary>
	internal static IQueryable<UserProfile> ApplyChildFilters(this IQueryable<UserProfile> users, UserSearchFilter filter)
	{
		var (gender, minimumAge, maximumAge) = (filter.ChildGender, filter.MinimumChildAge, filter.MaximumChildAge);
		if (gender is null && minimumAge is null && maximumAge is null)
		{
			return users;
		}

		return users.Where(user => user.ChildProfiles.Any(child =>
			(gender == null || child.Gender == gender) &&
			(minimumAge == null || child.Age >= minimumAge) &&
			(maximumAge == null || child.Age <= maximumAge)));
	}
}
