using System.Net;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jordnaer.Tests.Profile;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class ProfilePrivacyTests(JordnaerWebApplicationFactory factory)
{
	private readonly string _unique = Guid.NewGuid().ToString("N");

	private HttpClient CreateLoggedOutClient() =>
		factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

	private async Task<UserProfile> AddProfileAsync()
	{
		var id = Guid.NewGuid().ToString();
		var profile = new UserProfile
		{
			Id = id,
			UserName = $"anna{_unique}",
			FirstName = $"Anna{_unique}",
			ChildProfiles = [new ChildProfile { FirstName = $"Alma{_unique}", UserProfileId = id }]
		};

		var contextFactory = factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using var context = await contextFactory.CreateDbContextAsync();
		context.Users.Add(new ApplicationUser { Id = id, UserName = $"{_unique}@example.com" });
		context.UserProfiles.Add(profile);
		await context.SaveChangesAsync();

		return profile;
	}

	[Fact]
	public async Task Profile_LoggedOut_RedirectsToLogin_WithoutPersonalData()
	{
		var profile = await AddProfileAsync();
		using var client = CreateLoggedOutClient();

		var response = await client.GetAsync($"/{profile.UserName}");
		var html = await response.Content.ReadAsStringAsync();

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.ToString().Should().Contain("Account/Login").And.Contain(profile.UserName);
		html.Should().NotContain($"Anna{_unique}").And.NotContain($"Alma{_unique}");
	}

	[Fact]
	public async Task UnknownProfile_LoggedOut_DoesNotRedirectToLogin()
	{
		using var client = CreateLoggedOutClient();

		var response = await client.GetAsync($"/findes-ikke-{_unique}");

		response.StatusCode.Should().NotBe(HttpStatusCode.Redirect);
	}

	[Fact]
	public async Task UserSearch_LoggedOut_RedirectsToLogin()
	{
		using var client = CreateLoggedOutClient();

		var response = await client.GetAsync("/users");

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.ToString().Should().Contain("/Account/Login");
	}

	[Fact]
	public async Task GroupPage_LoggedOut_DoesNotShowMembers()
	{
		var profile = await AddProfileAsync();
		var group = new Group
		{
			Id = Guid.NewGuid(),
			Name = $"Gruppe{_unique}",
			ShortDescription = "Vi leger sammen",
			CreatedUtc = DateTime.UtcNow
		};
		var contextFactory = factory.Services.GetRequiredService<IDbContextFactory<JordnaerDbContext>>();
		await using (var context = await contextFactory.CreateDbContextAsync())
		{
			context.Groups.Add(group);
			context.GroupMemberships.Add(new GroupMembership
			{
				GroupId = group.Id,
				UserProfileId = profile.Id,
				MembershipStatus = MembershipStatus.Active
			});
			await context.SaveChangesAsync();
		}

		using var client = CreateLoggedOutClient();
		var html = await client.GetStringAsync($"/groups/{group.Name}");

		html.Should().Contain("Log ind for at se medlemmerne");
		html.Should().NotContain(profile.UserName).And.NotContain($"Anna{_unique}");
	}

	[Fact]
	public void PublicDtos_DoNotCarryBirthDatesOrContactDetails()
	{
		var properties = new[] { typeof(ProfileDto), typeof(ChildProfileDto), typeof(ChildDto) }
						 .SelectMany(type => type.GetProperties())
						 .Select(property => property.Name);

		properties.Should().NotContain(["DateOfBirth", "PhoneNumber", "Address"]);
	}
}
