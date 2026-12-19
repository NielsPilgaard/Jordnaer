using Jordnaer.Components.Account;
using Jordnaer.Database;
using Jordnaer.Features.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Serilog;

namespace Jordnaer.Extensions;

public static class AuthenticationExtensions
{
	private static Task HandleRemoteAuthenticationFailure(RemoteFailureContext context, string provider)
	{
		if (context.Failure?.Message.Contains("access_denied") == true ||
			context.Failure?.Message.Contains("Access was denied") == true)
		{
			var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<RemoteFailureContext>>();

			logger.LogInformation("User cancelled {Provider} login", provider);

			// SameSite=Strict cookies are not sent when the redirect chain starts at the provider's site
			context.Response.Cookies.Append(
				IdentityRedirectManager.StatusCookieName,
				$"Login med {provider} blev afbrudt.",
				new CookieOptions
				{
					SameSite = SameSiteMode.Lax,
					HttpOnly = true,
					IsEssential = true,
					Secure = context.Request.IsHttps,
					MaxAge = TimeSpan.FromSeconds(5)
				});

			context.Response.Redirect(GetCancelledLoginRedirectUrl(context.Properties?.RedirectUri));
			context.HandleResponse();
		}

		return Task.CompletedTask;
	}

	/// <summary>
	/// Returns the page the user started from: account management when linking a login, otherwise the login page.
	/// </summary>
	private static string GetCancelledLoginRedirectUrl(string? callbackUrl)
	{
		const string loginPath = "/Account/Login";
		const string manageLoginsPath = "/Account/Manage/ExternalLogins";

		var queryStart = callbackUrl?.IndexOf('?') ?? -1;
		if (callbackUrl is null || queryStart < 0)
		{
			return loginPath;
		}

		if (callbackUrl[..queryStart].EndsWith(manageLoginsPath, StringComparison.OrdinalIgnoreCase))
		{
			return manageLoginsPath;
		}

		var returnUrl = QueryHelpers.ParseQuery(callbackUrl[queryStart..])["ReturnUrl"].ToString();

		return string.IsNullOrEmpty(returnUrl)
			? loginPath
			: QueryHelpers.AddQueryString(loginPath, "ReturnUrl", returnUrl);
	}

	public static WebApplicationBuilder AddAuthentication(this WebApplicationBuilder builder)
	{
		builder.Services.AddCascadingAuthenticationState();
		builder.Services.AddScoped<IdentityUserAccessor>();
		builder.Services.AddScoped<IdentityRedirectManager>();
		builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
		builder.Services.AddCurrentUser();

		builder.Services
			   .AddAuthentication(options =>
			   {
				   options.DefaultScheme = IdentityConstants.ApplicationScheme;
				   options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
			   })
			   .AddFacebookAuthentication(builder.Configuration, builder.Environment.IsDevelopment())
			   .AddMicrosoftAuthentication(builder.Configuration, builder.Environment.IsDevelopment())
			   .AddGoogleAuthentication(builder.Configuration, builder.Environment.IsDevelopment())
			   .AddIdentityCookies();

		builder.Services
			   .AddIdentityCore<ApplicationUser>(options =>
			   {
				   options.SignIn.RequireConfirmedAccount = true;

				   // Non-default
				   options.Password.RequiredLength = 8;
				   options.Password.RequireNonAlphanumeric = false;

				   // Same as defaults, set in case the defaults change
				   options.Password.RequireDigit = true;
				   options.Password.RequireLowercase = true;
				   options.Password.RequireUppercase = true;

				   options.User.RequireUniqueEmail = true;
			   })
			   .AddRoles<IdentityRole>()
			   .AddEntityFrameworkStores<JordnaerDbContext>()
			   .AddSignInManager()
			   .AddDefaultTokenProviders();

		return builder;
	}

	private static AuthenticationBuilder AddGoogleAuthentication(
		this AuthenticationBuilder builder,
		ConfigurationManager configuration,
		bool isDevelopment)
	{
		const string provider = "Google";

		var googleOptions = new GoogleOptions();
		configuration.GetSection($"Authentication:Schemes:{provider}").Bind(googleOptions);

		if ((string.IsNullOrEmpty(googleOptions.ClientId) || string.IsNullOrEmpty(googleOptions.ClientSecret))
			&& isDevelopment)
		{
			Log.Warning("{Provider} Authentication is not enabled, " +
						"because it's configuration section was not set. " +
						"SectionName {SectionName}",
						provider, $"Authentication:Schemes:{provider}");

			return builder;
		}

		builder.AddGoogle(options =>
		{
			options.ClientId = googleOptions.ClientId;
			options.ClientSecret = googleOptions.ClientSecret;
			options.SaveTokens = true;
			options.Events.OnRemoteFailure = context => HandleRemoteAuthenticationFailure(context, provider);
		});

		return builder;
	}

	private static AuthenticationBuilder AddFacebookAuthentication(
		this AuthenticationBuilder builder,
		ConfigurationManager configuration,
		bool isDevelopment)
	{
		const string provider = "Facebook";

		var facebookOptions = new FacebookOptions();
		configuration.GetSection($"Authentication:Schemes:{provider}").Bind(facebookOptions);

		if ((string.IsNullOrEmpty(facebookOptions.AppId) || string.IsNullOrEmpty(facebookOptions.AppSecret))
			&& isDevelopment)
		{
			Log.Warning("{Provider} Authentication is not enabled, " +
							"because it's configuration section was not set. " +
							"SectionName {SectionName}",
						provider, $"Authentication:Schemes:{provider}");

			return builder;
		}

		builder.AddFacebook(options =>
		{
			options.AppId = facebookOptions.AppId;
			options.AppSecret = facebookOptions.AppSecret;
			options.SaveTokens = true;
			options.Events.OnRemoteFailure = context => HandleRemoteAuthenticationFailure(context, provider);
		});

		return builder;
	}

	private static AuthenticationBuilder AddMicrosoftAuthentication(
		this AuthenticationBuilder builder,
		ConfigurationManager configuration,
		bool isDevelopment)
	{
		const string provider = "Microsoft";

		var microsoftAccountOptions = new MicrosoftAccountOptions();
		configuration.GetSection($"Authentication:Schemes:{provider}").Bind(microsoftAccountOptions);

		if ((string.IsNullOrEmpty(microsoftAccountOptions.ClientId) || string.IsNullOrEmpty(microsoftAccountOptions.ClientSecret))
			&& isDevelopment)
		{
			Log.Warning("{Provider} Authentication is not enabled, " +
						"because it's configuration section was not set. " +
						"SectionName {SectionName}",
						provider, $"Authentication:Schemes:{provider}");
			return builder;
		}

		builder.AddMicrosoftAccount(options =>
		{
			options.ClientId = microsoftAccountOptions.ClientId;
			options.ClientSecret = microsoftAccountOptions.ClientSecret;
			options.SaveTokens = true;
			options.Events.OnRemoteFailure = context => HandleRemoteAuthenticationFailure(context, provider);
		});

		return builder;
	}
}
