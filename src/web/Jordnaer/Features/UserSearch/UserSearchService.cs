using Jordnaer.Database;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Profile;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;

namespace Jordnaer.Features.UserSearch;

public interface IUserSearchService
{
	/// <param name="filter"></param>
	/// <param name="currentUserId">Left out of the result, because people aren't looking for themselves.</param>
	/// <param name="cancellationToken"></param>
	Task<UserSearchResult> GetUsersAsync(UserSearchFilter filter, string? currentUserId = null, CancellationToken cancellationToken = default);
	Task<List<UserSlim>> GetUsersByNameAsync(string currentUserId, string searchString, CancellationToken cancellationToken = default);
}

public class UserSearchService(
	ILocationService locationService,
	IDbContextFactory<JordnaerDbContext> contextFactory)
	: IUserSearchService
{
	private const int ShortDescriptionLength = 160;

	public async Task<List<UserSlim>> GetUsersByNameAsync(string currentUserId, string searchString, CancellationToken cancellationToken = default)
	{
		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var users = context.UserProfiles.ApplyNameFilter(searchString);

		var firstTenUsers = await users
			.Where(user => user.Id != currentUserId)
			.OrderBy(user => searchString.StartsWith(searchString))
			.Take(11) // We take 11 to let the frontend know we might have more than it searched for
			.Select(user => new UserSlim
			{
				ProfilePictureUrl = user.ProfilePictureUrl,
				DisplayName = $"{user.FirstName} {user.LastName}",
				Id = user.Id,
				UserName = user.UserName
			})
		   .AsNoTracking()
		   .ToListAsync(cancellationToken);

		return firstTenUsers;
	}

	public async Task<UserSearchResult> GetUsersAsync(UserSearchFilter filter, string? currentUserId = null, CancellationToken cancellationToken = default)
	{
		JordnaerMetrics.UserSearchesCounter.Add(1, MakeTagList(filter));

		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var users = context.UserProfiles
							.AsNoTracking()
							.Where(user => !string.IsNullOrEmpty(user.UserName) && user.Id != currentUserId)
							.AsQueryable();

		users = users.ApplyChildFilters(filter);
		users = users.ApplyNameFilter(filter.Name);
		users = users.ApplyCategoryFilter(filter);

		// Apply location filter (returns List<UserProfile>)
		(users, var isOrdered) = await users.ApplyLocationFilter(
									 filter,
									 locationService,
									 cancellationToken);

		if (!isOrdered)
		{
			users = users.OrderBy(user => user.CreatedUtc);
		}

		var totalCount = await users.CountAsync(cancellationToken);

		var usersToSkip = filter.PageNumber == 1 ? 0 : (filter.PageNumber - 1) * filter.PageSize;
		var paginatedUsers = await users
								   .Skip(usersToSkip)
								   .Take(filter.PageSize)
								   .AsSingleQuery()
								   .Select(user => new UserDto
								   {
									   Id = user.Id,
									   ShortDescription = user.Description,
									   ProfilePictureUrl = user.ProfilePictureUrl,
									   UserName = user.UserName,
									   FirstName = user.FirstName,
									   LastName = user.LastName,
									   ZipCode = user.ZipCode,
									   City = user.City,
									   Categories = user.Categories.Select(category => category.Name).ToList(),
									   Children = user.ChildProfiles.Select(child => new ChildDto
									   {
										   FirstName = child.FirstName,
										   LastName = child.LastName,
										   Gender = child.Gender,
										   Age = child.Age
									   }).ToList()
								   })
								   .ToListAsync(cancellationToken);

		foreach (var user in paginatedUsers)
		{
			user.ShortDescription = MarkdownRenderer.ToPlainText(user.ShortDescription, ShortDescriptionLength);
		}

		return new UserSearchResult { TotalCount = totalCount, Users = paginatedUsers };
	}

	private static ReadOnlySpan<KeyValuePair<string, object?>> MakeTagList(UserSearchFilter filter)
	{
		return new KeyValuePair<string, object?>[]
		{
			new(nameof(filter.Location), filter.Location),
			new(nameof(filter.Categories), string.Join(',', filter.Categories ?? [])),
			new(nameof(filter.WithinRadiusKilometers), filter.WithinRadiusKilometers)
		};
	}
}