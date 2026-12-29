using System.ComponentModel.DataAnnotations;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Profile;
using Jordnaer.Shared;
using Jordnaer.Tests.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Jordnaer.Tests.Profile;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(SqlServerContainerCollection))]
public class ReservedUserNameTests(SqlServerContainer<JordnaerDbContext> sqlServerContainer)
{
	[Theory]
	[InlineData("invite", false)]
	[InlineData("Invite", false)]
	[InlineData("invite2", true)]
	public void UserName_CanNotBeReserved(string userName, bool expected)
	{
		var profile = new UserProfile { Id = "1", UserName = userName };

		Validator.TryValidateObject(profile, new ValidationContext(profile), null, validateAllProperties: true).Should().Be(expected);
	}

	[Fact]
	public async Task GeneratedUserName_SkipsReservedNames()
	{
		var contextFactory = Substitute.For<IDbContextFactory<JordnaerDbContext>>();
		contextFactory.CreateDbContextAsync(Arg.Any<CancellationToken>()).Returns(_ => sqlServerContainer.CreateContext());
		var service = new ProfileService(contextFactory,
			new CurrentUser(),
			Substitute.For<ILogger<ProfileService>>(),
			Substitute.For<IProfileCache>(),
			Substitute.For<IPublishEndpoint>());

		var result = await service.GenerateUniqueUsernameAsync("Inv", "Ite");

		result.AsT0.Value.Should().StartWith("invite").And.NotBe("invite");
	}
}
