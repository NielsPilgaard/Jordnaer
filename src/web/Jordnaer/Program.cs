using Azure.Storage.Blobs;
using Blazored.LocalStorage;
using Blazored.SessionStorage;
using Jordnaer.Components;
using Jordnaer.Components.Account;
using Jordnaer.Database;
using Jordnaer.Extensions;
using Jordnaer.Features.Ad;
using Jordnaer.Features.Authentication;
using Jordnaer.Features.Category;
using Jordnaer.Features.Chat;
using Jordnaer.Features.DeleteUser;
using Jordnaer.Features.Email;
using Jordnaer.Features.Groups;
using Jordnaer.Features.GroupSearch;
using Jordnaer.Features.HjemGroups;
using Jordnaer.Features.Images;
using Jordnaer.Features.Membership;
using Jordnaer.Features.GroupPosts;
using Jordnaer.Features.LandingPage;
using Jordnaer.Features.Metrics;
using Jordnaer.Features.Notifications;
using Jordnaer.Features.Partners;
using Jordnaer.Features.Posts;
using Jordnaer.Features.PostSearch;
using Jordnaer.Features.SEO;
using Jordnaer.Features.Sharing;
using Jordnaer.Features.StaticPages;
using Jordnaer.Features.Map;
using Jordnaer.Features.Profile;
using Jordnaer.Features.Search;
using Jordnaer.Features.UserSearch;
using Jordnaer.Shared;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.FeatureManagement;
using Serilog;
using System.Text.Json.Serialization;

Log.Logger = new LoggerConfiguration()
			 .WriteTo.Console()
			 .CreateBootstrapLogger();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(30));

builder.Services.AddRazorComponents()
	   .AddInteractiveServerComponents();

builder.Services.AddFeatureManagement();

builder.AddAppOptions();

builder.AddAuthentication();

builder.Services.AddAuthorization(options =>
{
	options.AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
		policy.RequireRole(AppRoles.Admin));
	options.AddPolicy(AuthorizationPolicies.PartnerAccess, policy =>
		policy.RequireRole(AppRoles.Partner));
});

builder.AddSerilog();

builder.AddDatabase();

builder.Services.AddMediator(options => options.ServiceLifetime = ServiceLifetime.Scoped);

builder.Services.AddHttpClient(HttpClients.Default)
				.AddStandardResilienceHandler();

builder.Services.AddUserSearchFeature();

builder.Services.ConfigureHttpJsonOptions(options =>
	options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.AddEmailServices();

builder.AddDeleteUserFeature();

builder.Services.AddSingleton(_ =>
	new BlobServiceClient(builder.Configuration.GetConnectionString("AzureBlobStorage")));

builder.Services.AddAzureBlobStorageDataProtection();

builder.AddMassTransit();

builder.AddSignalR();

builder.Services.AddScoped<IImageService, ImageService>();

builder.AddAuthenticationFeature();

builder.AddSearchServices();
builder.AddGroupServices();
builder.AddGroupSearchServices();

builder.AddCategoryServices();
builder.AddProfileServices();
builder.AddChatServices();
builder.AddMembershipServices();
builder.AddNotificationServices();
builder.AddPostFeature();
builder.AddGroupPostFeature();
builder.AddPostSearchFeature();
builder.AddSharingFeature();
builder.AddPartnerServices();
builder.AddAdServices();
builder.AddHjemGroupServices();

builder.AddMudBlazor();

builder.Services.AddBlazoredLocalStorage();
builder.Services.AddBlazoredSessionStorage();

builder.AddFusionCache();

builder.Services.AddAdressevaelgerClient();

builder.Services.AddScoped<ILeafletMapInterop, LeafletMapInterop>();

builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

builder.AddOpenTelemetry();

builder.Services.AddScoped<UserSearchResultCache>();
builder.Services.AddScoped<GroupSearchResultCache>();

builder.Services.AddHttpContextAccessor();

builder.Services.AddRazorPages();

var app = builder.Build();

app.UseSecurityHeaders(policies => policies.AddFrameOptionsDeny()
										   .AddXssProtectionBlock()
										   .AddContentTypeOptionsNoSniff()
										   .AddStrictTransportSecurityMaxAge()
										   .AddReferrerPolicyStrictOriginWhenCrossOrigin()
										   .RemoveServerHeader());

app.UseReverseProxyHeaderForwarding();

if (app.Environment.IsDevelopment())
{
	await app.InitializeDatabaseAsync();
}
else
{
	app.UseResponseCompression();
	// NavigationManager can only be initialized once per scope, so the error page needs its own
	app.UseExceptionHandler("/Error", createScopeForErrors: true);
	// The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
	app.UseHsts();
	app.UseHttpsRedirection();
}

app.MapStaticAssets();

app.UseRouting();

app.UseSerilog();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.UseStaticLandingPage();

app.MapRazorPages();

app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode();

app.MapAdditionalIdentityEndpoints();

app.MapObservabilityEndpoints();

app.MapHub<ChatHub>("/hubs/chat");
app.MapHub<NotificationHub>("/hubs/notifications");

app.MapSitemap();

app.MapStaticPages();
app.MapLandingPageGroups();

// Old address of the partner page
app.MapGet("/partners", (HttpRequest request) => Results.Redirect($"/partnere{request.QueryString}", permanent: true))
   .ExcludeFromDescription();

// Old address of the post search
app.MapGet("/posts/search", (HttpRequest request) => Results.Redirect($"/posts{request.QueryString}", permanent: true))
   .ExcludeFromDescription();

// Old addresses of the group page. The order puts them before OldGroupPages.razor, which has the same routes.
app.MapGet("/groups/discover", (HttpRequest request) => Results.Redirect($"/groups{request.QueryString}", permanent: true))
   .WithOrder(-1)
   .ExcludeFromDescription();
app.MapGet("/groups/my-groups", (HttpRequest request) => Results.Redirect($"/groups{request.QueryString}", permanent: true))
   .WithOrder(-1)
   .ExcludeFromDescription();

app.Lifetime.ApplicationStarted.Register(JordnaerMetrics.InitializeFunnelCounters);

try
{
	app.Run();
}
catch (Exception exception)
{
	Log.Fatal(exception, "An unhandled exception occurred.");
}
finally
{
	await Log.CloseAndFlushAsync();
}

namespace Jordnaer
{
	public class Program;
}