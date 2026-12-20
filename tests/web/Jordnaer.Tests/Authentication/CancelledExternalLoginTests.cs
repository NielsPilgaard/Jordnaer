using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using Jordnaer.Database;
using Jordnaer.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jordnaer.Tests.Authentication;

[Trait("Category", "IntegrationTest")]
[Collection(nameof(JordnaerWebApplicationFactoryCollection))]
public class CancelledExternalLoginTests(JordnaerWebApplicationFactory factory)
{
	private WebApplicationFactory<Program> CreateApp() => factory.WithWebHostBuilder(builder =>
	{
		builder.UseSetting("Authentication:Schemes:Facebook:AppId", "test");
		builder.UseSetting("Authentication:Schemes:Facebook:AppSecret", "test");
		builder.UseSetting("Authentication:Schemes:Google:ClientId", "test");
		builder.UseSetting("Authentication:Schemes:Google:ClientSecret", "test");
		builder.UseSetting("Authentication:Schemes:Microsoft:ClientId", "test");
		builder.UseSetting("Authentication:Schemes:Microsoft:ClientSecret", "test");
	});

	private static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
		app.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			BaseAddress = new Uri("https://localhost")
		});

	private static async Task<HttpResponseMessage> PostFormAsync(
		HttpClient client, string pageUrl, string action, Dictionary<string, string> fields)
	{
		var html = await client.GetStringAsync(pageUrl);
		var token = Regex.Match(html, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
		fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token);

		return await client.PostAsync(action, new FormUrlEncodedContent(fields));
	}

	private static async Task<HttpResponseMessage> CancelAsync(HttpClient client, HttpResponseMessage challenge, string provider)
	{
		challenge.StatusCode.Should().Be(HttpStatusCode.Redirect);
		var state = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query)["state"].ToString();

		return await client.GetAsync(QueryHelpers.AddQueryString(
			$"/signin-{provider.ToLowerInvariant()}",
			new Dictionary<string, string?> { ["error"] = "access_denied", ["state"] = state }));
	}

	private static async Task AssertRedirectsWithMessageAsync(
		HttpClient client, HttpResponseMessage response, string provider, string expectedLocation)
	{
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.ToString().Should().Be(expectedLocation);

		// A Strict cookie is dropped by browsers here, as the navigation starts at the provider's site
		response.Headers.GetValues("Set-Cookie").Should()
				.ContainSingle(cookie => cookie.StartsWith("Identity.StatusMessage="))
				.Which.Should().ContainEquivalentOf("samesite=lax");

		var page = await client.GetAsync(response.Headers.Location);
		page.StatusCode.Should().Be(HttpStatusCode.OK);
		(await page.Content.ReadAsStringAsync()).Should().Contain($"Login med {provider} blev afbrudt.");
	}

	[Theory]
	[InlineData("Facebook", "/groups?a=1&b=2", "/Account/Login?ReturnUrl=%2Fgroups%3Fa%3D1%26b%3D2")]
	[InlineData("Google", "/groups", "/Account/Login?ReturnUrl=%2Fgroups")]
	[InlineData("Microsoft", "", "/Account/Login")]
	public async Task CancelledLogin_ReturnsToLoginPage_WithReturnUrlAndMessage(
		string provider, string returnUrl, string expectedLocation)
	{
		await using var app = CreateApp();
		using var client = CreateClient(app);

		var challenge = await PostFormAsync(client, "/Account/Login", "/Account/PerformExternalLogin",
			new Dictionary<string, string> { ["provider"] = provider, ["returnUrl"] = returnUrl });
		var response = await CancelAsync(client, challenge, provider);

		await AssertRedirectsWithMessageAsync(client, response, provider, expectedLocation);
	}

	[Fact]
	public async Task CancelledLinking_ReturnsToExternalLoginsPage_WithMessage()
	{
		const string manageLoginsPath = "/Account/Manage/ExternalLogins";
		const string password = "Password123";
		var email = $"{Guid.NewGuid():N}@example.com";

		await using var app = CreateApp();
		using var client = CreateClient(app);

		await using (var scope = app.Services.CreateAsyncScope())
		{
			var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
			(await userManager.CreateAsync(user, password)).Succeeded.Should().BeTrue();
		}

		var login = await PostFormAsync(client, "/Account/Login", "/Account/Login",
			new Dictionary<string, string>
			{
				["_handler"] = "login",
				["Input.Email"] = email,
				["Input.Password"] = password
			});
		login.StatusCode.Should().Be(HttpStatusCode.Redirect);

		var challenge = await PostFormAsync(client, manageLoginsPath, "/Account/Manage/LinkExternalLogin",
			new Dictionary<string, string> { ["provider"] = "Google" });
		var response = await CancelAsync(client, challenge, "Google");

		await AssertRedirectsWithMessageAsync(client, response, "Google", manageLoginsPath);
	}
}
