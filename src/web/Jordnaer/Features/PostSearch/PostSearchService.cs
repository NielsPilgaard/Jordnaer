using Jordnaer.Database;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Profile;
using Jordnaer.Models;
using Jordnaer.Shared;
using Microsoft.EntityFrameworkCore;
using OneOf;
using OneOf.Types;

namespace Jordnaer.Features.PostSearch;

public class PostSearchService(
	IDbContextFactory<JordnaerDbContext> contextFactory,
	ILocationService locationService,
	ILogger<PostSearchService> logger)
{
	public async Task<OneOf<PostSearchResult, Error<string>>> GetPostsAsync(PostSearchFilter filter,
		string? cursor = null,
		CancellationToken cancellationToken = default)
	{
		JordnaerMetrics.PostSearchesCounter.Add(1, MakeTagList(filter));

		await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

		var query = context.Posts
						   .AsNoTracking()
						   .AsQueryable();

		query = ApplyCategoryFilter(filter, query);
		query = await ApplyLocationFilterAsync(filter, query, cancellationToken);
		query = ApplyContentFilter(filter.Contents, query);

		try
		{
			var (posts, nextCursor) = await GetPageAsync(query, filter.PageSize, cursor, cancellationToken);

			var totalCount = await query.CountAsync(cancellationToken);

			return new PostSearchResult
			{
				Posts = posts,
				TotalCount = totalCount,
				NextCursor = nextCursor
			};
		}
		catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogError(exception, "Exception occurred during post search. " +
									   "Query: {Query}", query.ToQueryString());
		}

		return new Error<string>(ErrorMessages.Something_Went_Wrong_Try_Again);
	}

	internal async Task<IQueryable<Post>> ApplyLocationFilterAsync(
		PostSearchFilter filter,
		IQueryable<Post> posts,
		CancellationToken cancellationToken = default)
	{
		if (filter.WithinRadiusKilometers is null ||
			string.IsNullOrEmpty(filter.Location) ||
			await locationService.GetLocationFromZipCodeAsync(filter.Location, cancellationToken) is not { Location: var location })
		{
			return posts;
		}

		var radiusMeters = filter.WithinRadiusKilometers.Value * 1000;

		// Use SQL Server's built-in distance calculation with geography type
		posts = posts.Where(p => p.Location != null && p.Location.IsWithinDistance(location, radiusMeters));

		return posts;
	}

	internal static IQueryable<Post> ApplyCategoryFilter(PostSearchFilter filter, IQueryable<Post> posts)
	{
		if (filter.Categories is null || filter.Categories.Length is 0)
		{
			return posts;
		}

		// This ToList prevents a LINQ translation issue on Ubuntu
		var categories = filter.Categories.ToList();

		posts = posts.Where(user => user.Categories.Any(category => categories.Contains(category.Name)));

		return posts;
	}

	internal static IQueryable<Post> ApplyContentFilter(string? filter, IQueryable<Post> posts)
	{
		if (!string.IsNullOrWhiteSpace(filter))
		{
			posts = posts.Where(post => EF.Functions.Like(post.Text, $"%{filter}%"));
		}

		return posts;
	}

	public async Task<OneOf<PostSearchResult, Error<string>>> GetRecentPostsAsync(
		int pageSize = 10,
		string? cursor = null,
		CancellationToken cancellationToken = default)
	{
		try
		{
			await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

			var query = context.Posts
							   .AsNoTracking()
							   .AsQueryable();

			var (posts, nextCursor) = await GetPageAsync(query, pageSize, cursor, cancellationToken);

			return new PostSearchResult
			{
				Posts = posts,
				TotalCount = 0, // Not meaningful for cursor-based pagination
				NextCursor = nextCursor // HasMore is computed from NextCursor
			};
		}
		catch (Exception exception)
		{
			logger.LogError(exception, "Exception occurred while loading recent posts. " +
										"Cursor: {Cursor}, PageSize: {PageSize}", cursor, pageSize);
			return new Error<string>(ErrorMessages.Something_Went_Wrong_Try_Again);
		}
	}

	/// <summary>
	/// The cursor is the time of the last post, so new and deleted posts don't move the pages.
	/// </summary>
	private static async Task<(List<PostDto> Posts, string? NextCursor)> GetPageAsync(
		IQueryable<Post> query,
		int pageSize,
		string? cursor,
		CancellationToken cancellationToken)
	{
		if (!string.IsNullOrEmpty(cursor) && DateTimeOffset.TryParse(cursor, out var cursorDate))
		{
			query = query.Where(x => x.CreatedUtc < cursorDate);
		}

		// Fetch one extra to determine if there are more results
		var posts = await query
						   .Include(x => x.UserProfile)
						   .Include(x => x.Categories)
						   .OrderByDescending(x => x.CreatedUtc)
						   .Take(pageSize + 1)
						   .Select(x => x.ToPostDto())
						   .ToListAsync(cancellationToken);

		if (posts.Count <= pageSize)
		{
			return (posts, null);
		}

		posts.RemoveAt(posts.Count - 1);
		return (posts, posts[^1].CreatedUtc.ToString("O"));
	}

	private static ReadOnlySpan<KeyValuePair<string, object?>> MakeTagList(PostSearchFilter filter)
	{
		return new KeyValuePair<string, object?>[]
		{
			new(nameof(filter.Location), filter.Location),
			new(nameof(filter.Categories), string.Join(',', filter.Categories ?? [])),
			new(nameof(filter.WithinRadiusKilometers), filter.WithinRadiusKilometers)
		};
	}
}