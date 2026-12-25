using System.Diagnostics.Metrics;

namespace Jordnaer.Tests.Infrastructure;

/// <summary>
/// Adds up what a counter records while the listener exists.
/// </summary>
public sealed class CountingListener : IDisposable
{
	private readonly MeterListener _listener = new();
	private int _total;

	public CountingListener(Instrument instrument)
	{
		_listener.SetMeasurementEventCallback<int>((_, measurement, _, _) => Interlocked.Add(ref _total, measurement));
		_listener.EnableMeasurementEvents(instrument);
		_listener.Start();
	}

	public int Total => _total;

	public void Dispose() => _listener.Dispose();
}
