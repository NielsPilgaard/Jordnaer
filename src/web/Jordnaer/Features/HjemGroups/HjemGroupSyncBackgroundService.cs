namespace Jordnaer.Features.HjemGroups;

/// <summary>
/// Runs <see cref="HjemGroupSyncService"/> shortly after startup and then once a day.
/// </summary>
public class HjemGroupSyncBackgroundService(
	IServiceScopeFactory scopeFactory,
	ILogger<HjemGroupSyncBackgroundService> logger) : BackgroundService
{
	private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(5);
	private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			await Task.Delay(StartupDelay, stoppingToken);

			using var timer = new PeriodicTimer(Interval);
			do
			{
				try
				{
					await using var scope = scopeFactory.CreateAsyncScope();
					await scope.ServiceProvider.GetRequiredService<HjemGroupSyncService>().SyncAsync(stoppingToken);
				}
				catch (Exception exception) when (exception is not OperationCanceledException)
				{
					logger.LogError(exception, "HJEM group sync failed");
				}
			}
			while (await timer.WaitForNextTickAsync(stoppingToken));
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
		}
	}
}
