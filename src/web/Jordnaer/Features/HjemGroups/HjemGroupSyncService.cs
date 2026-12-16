using System.Globalization;
using System.Net;
using System.Text;
using Jordnaer.Extensions;
using Jordnaer.Features.Email;
using MassTransit;

namespace Jordnaer.Features.HjemGroups;

/// <summary>
/// Keeps the HJEM groups shown on the map in line with the lokalafdelinger and lokalrepræsentanter listed on hjemlo.dk.
/// Changes go live straight away; a summary is emailed to the contact address.
/// </summary>
public class HjemGroupSyncService(
	IHttpClientFactory httpClientFactory,
	HjemGroupAdminService adminService,
	IPublishEndpoint publishEndpoint,
	ILogger<HjemGroupSyncService> logger)
{
	private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(1);
	private const long MaxDownloadBytes = 5 * 1024 * 1024;

	public async Task SyncAsync(CancellationToken cancellationToken = default)
	{
		// The resilience handler's timeout ends at the response headers, so bound the body read too.
		using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		downloadCts.CancelAfter(DownloadTimeout);

		// The factory hands out a fresh HttpClient, so the buffer limit can still be set.
		var client = httpClientFactory.CreateClient(HttpClients.Default);
		client.MaxResponseContentBufferSize = MaxDownloadBytes;

		string html;
		try
		{
			html = await client.GetStringAsync(HjemloSiteParser.RepresentativesPageUrl, downloadCts.Token);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			logger.LogError("HJEM group sync skipped: downloading hjemlo.dk took longer than {Timeout}.", DownloadTimeout);
			return;
		}

		var siteAreas = HjemloSiteParser.Parse(html);

		var loadResult = await adminService.LoadAsync(cancellationToken);
		if (loadResult.TryPickT1(out var loadError, out var existing))
		{
			logger.LogError("HJEM group sync skipped: could not load current entries. {Message}", loadError.Message);
			return;
		}

		var result = HjemGroupSync.Compute(existing, siteAreas, adminService.Geocode);

		if (result.AbortReason is not null)
		{
			logger.LogError("HJEM group sync aborted: {Reason}", result.AbortReason);
			await SendSummaryEmailAsync(result, cancellationToken);
			return;
		}

		if (result.Unresolved.Count > 0)
		{
			logger.LogWarning("HJEM group sync could not place these areas on the map: {Areas}",
				string.Join(", ", result.Unresolved.Select(area => area.Area)));
		}

		if (!result.HasChanges)
		{
			logger.LogInformation("HJEM group sync found no changes ({Count} entries).", existing.Count);
			if (result.Unresolved.Count > 0)
			{
				await SendSummaryEmailAsync(result, cancellationToken);
			}

			return;
		}

		var saveResult = await adminService.SaveAsync(result.Entries, cancellationToken);
		if (saveResult.TryPickT1(out var saveError, out _))
		{
			logger.LogError("HJEM group sync could not save changes. {Message}", saveError.Message);
			return;
		}

		logger.LogInformation("HJEM group sync added {Added} and removed {Removed} entries.",
			result.Added.Count, result.Removed.Count);

		await SendSummaryEmailAsync(result, cancellationToken);
	}

	private Task SendSummaryEmailAsync(HjemGroupSyncResult result, CancellationToken cancellationToken) =>
		publishEndpoint.Publish(new SendEmail
		{
			Subject = result.AbortReason is null
				? "HJEM grupper opdateret fra hjemlo.dk"
				: "HJEM grupper: synkronisering med hjemlo.dk stoppet",
			HtmlContent = BuildSummaryHtml(result),
			To = [EmailConstants.ContactEmail]
		}, cancellationToken);

	internal static string BuildSummaryHtml(HjemGroupSyncResult result)
	{
		var html = new StringBuilder();

		if (result.AbortReason is not null)
		{
			html.Append("<p><strong>Ingen ændringer gemt.</strong> ")
				.Append(WebUtility.HtmlEncode(result.AbortReason))
				.Append("</p>");
		}

		AppendList(html, result.AbortReason is null ? "Tilføjet" : "Ville være tilføjet",
			result.Added.Select(entry => $"{entry.Name} ({entry.ZipCode} {entry.City})"));
		AppendList(html, result.AbortReason is null ? "Fjernet" : "Ville være fjernet",
			result.Removed.Select(DescribeRemoved));
		AppendList(html, "Kunne ikke placeres på kortet (tilføj manuelt i backoffice)",
			result.Unresolved.Select(area => $"{area.Area} ({area.Type})"));

		return html.ToString();
	}

	/// <summary>
	/// Every field of a removed entry, so a wrong removal can be restored by hand in backoffice.
	/// </summary>
	private static string DescribeRemoved(HjemGroupEntry entry) =>
		string.Create(CultureInfo.InvariantCulture,
			$"{entry.Name} ({entry.Type}, {entry.ZipCode} {entry.City}, {entry.Latitude}, {entry.Longitude}, {entry.WebsiteUrl}{(entry.IconUrl is null ? "" : $", {entry.IconUrl}")})");

	private static void AppendList(StringBuilder html, string heading, IEnumerable<string> items)
	{
		var list = items.ToList();
		if (list.Count == 0)
		{
			return;
		}

		html.Append("<h4>").Append(WebUtility.HtmlEncode(heading)).Append("</h4><ul>");
		foreach (var item in list)
		{
			html.Append("<li>").Append(WebUtility.HtmlEncode(item)).Append("</li>");
		}

		html.Append("</ul>");
	}
}
