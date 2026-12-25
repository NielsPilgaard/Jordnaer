using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jordnaer.E2E.Tests.Infrastructure;

/// <summary>
/// Stands in for Azure Communication Services, so the app sends emails as it does in production, and tests can read them.
/// </summary>
public sealed class FakeEmailServer : IAsyncDisposable
{
	private readonly ConcurrentQueue<Email> _emails = new();
	private readonly WebApplication _app;

	private record Email(string To, string Subject, string Html);

	public FakeEmailServer()
	{
		var builder = WebApplication.CreateSlimBuilder();
		builder.Logging.ClearProviders();
		// A container reaches the host through its network address on Linux, and through loopback on Docker Desktop
		builder.WebHost.UseKestrel(options =>
			options.Listen(OperatingSystem.IsLinux() ? IPAddress.Any : IPAddress.Loopback, 0));
		_app = builder.Build();

		// https://learn.microsoft.com/rest/api/communication/email/email/send
		_app.MapPost("/emails:send", async (HttpRequest request) =>
		{
			var body = await request.ReadFromJsonAsync<JsonElement>();
			var content = body.GetProperty("content");
			foreach (var recipient in body.GetProperty("recipients").GetProperty("to").EnumerateArray())
			{
				_emails.Enqueue(new Email(recipient.GetProperty("address").GetString()!,
					content.GetProperty("subject").GetString()!,
					content.GetProperty("html").GetString()!));
			}

			var id = Guid.NewGuid();
			request.HttpContext.Response.Headers["Operation-Location"] = $"{request.Scheme}://{request.Host}/emails/operations/{id}";
			return Results.Json(new { id, status = "Running" }, statusCode: StatusCodes.Status202Accepted);
		});
		_app.MapGet("/emails/operations/{id}", (string id) => new { id, status = "Succeeded" });
	}

	public int Port => new Uri(_app.Services.GetRequiredService<IServer>()
		.Features.Get<IServerAddressesFeature>()!.Addresses.First()).Port;

	public Task StartAsync() => _app.StartAsync();

	/// <summary>
	/// Waits for an email and returns the address its button points to.
	/// </summary>
	public async Task<string> GetLinkAsync(string recipient, string subject, string path)
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
		while (true)
		{
			var email = _emails.FirstOrDefault(email => email.To == recipient && email.Subject.Contains(subject));
			if (email is not null)
			{
				var links = Regex.Matches(email.Html, "href=\"([^\"]+)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value));
				return links.First(link => link.Contains(path));
			}

			if (timeout.IsCancellationRequested)
			{
				throw new TimeoutException($"No email about '{subject}' was sent to {recipient}. " +
										   $"Sent: {string.Join(", ", _emails.Select(sent => $"{sent.To}: {sent.Subject}"))}");
			}

			await Task.Delay(100, CancellationToken.None);
		}
	}

	public ValueTask DisposeAsync() => _app.DisposeAsync();
}
