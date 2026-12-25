using System.Net.Http.Json;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.LandingPage;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZiggyCreatures.Caching.Fusion;

namespace Jordnaer.Tests.Features.LandingPage;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class LandingPageGroupsEndpointTests(JordnaerWebApplicationFactory factory) : IAsyncLifetime
{
	private readonly IDbContextFactory<JordnaerDbContext> _contextFactory =
		factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();

	public async Task InitializeAsync()
	{
		// Other tests leave groups behind in the shared database
		await using var context = await _contextFactory.CreateDbContextAsync();
		await context.Groups.ExecuteDeleteAsync();
		await factory.Services.GetRequiredService<IFusionCache>().ClearAsync();
	}

	public Task DisposeAsync() => InitializeAsync();

	private async Task AddGroupAsync(string name, int activeMembers, int pendingMembers = 0)
	{
		var statuses = Enumerable.Repeat(MembershipStatus.Active, activeMembers)
								 .Concat(Enumerable.Repeat(MembershipStatus.PendingApprovalFromGroup, pendingMembers));
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = name,
			ShortDescription = "Vi leger sammen",
			ProfilePictureUrl = "https://example.com/picture.webp",
			Address = "Hemmelig Vej 7",
			ZipCode = 8000,
			City = "Aarhus C",
			CreatedUtc = DateTime.UtcNow
		};

		await using var context = await _contextFactory.CreateDbContextAsync();
		context.Groups.Add(group);
		foreach (var status in statuses)
		{
			var userId = Guid.NewGuid().ToString();
			context.UserProfiles.Add(new UserProfile { Id = userId, UserName = userId });
			context.GroupMemberships.Add(new GroupMembership { GroupId = group.Id, UserProfileId = userId, MembershipStatus = status });
		}

		await context.SaveChangesAsync();
	}

	[Fact]
	public async Task ReturnsTheThreeLargestGroups_AndCountsOnlyActiveMembers()
	{
		await AddGroupAsync("Et medlem", 1);
		await AddGroupAsync("Mange venter", 0, pendingMembers: 5);
		await AddGroupAsync("Tre medlemmer", 3);
		await AddGroupAsync("To medlemmer", 2, pendingMembers: 1);
		using var client = factory.CreateClient();

		var groups = await client.GetFromJsonAsync<LandingPageGroup[]>(LandingPageGroupsEndpoint.Path);

		groups.Should().Equal(
			new LandingPageGroup("Tre medlemmer", "https://example.com/picture.webp", "8000 Aarhus C", "3 medlemmer"),
			new LandingPageGroup("To medlemmer", "https://example.com/picture.webp", "8000 Aarhus C", "2 medlemmer"),
			new LandingPageGroup("Et medlem", "https://example.com/picture.webp", "8000 Aarhus C", "1 medlem"));
	}

	[Fact]
	public async Task NeverReturnsTheAddress()
	{
		await AddGroupAsync("Legegruppe", 1);
		using var client = factory.CreateClient();

		var json = await client.GetStringAsync(LandingPageGroupsEndpoint.Path);

		json.Should().Contain("Legegruppe").And.NotContain("Hemmelig Vej");
	}

	[Fact]
	public async Task ReturnsAnEmptyList_WhenThereAreNoGroups()
	{
		using var client = factory.CreateClient();

		var groups = await client.GetFromJsonAsync<LandingPageGroup[]>(LandingPageGroupsEndpoint.Path);

		groups.Should().BeEmpty();
	}
}
