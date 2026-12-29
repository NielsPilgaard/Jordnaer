using System.Diagnostics.Metrics;

namespace Jordnaer.Tests.Infrastructure;

/// <summary>
/// Adds up what a counter records while the listener exists.
/// </summary>
public sealed class CountingListener : IDisposable
{
	private readonly MeterListener _listener = new();
	private int _total;

	/// <param name="instrument">The counter.</param>
	/// <param name="tag">Only adds up what is recorded with this tag. Null adds up everything.</param>
	public CountingListener(Instrument instrument, KeyValuePair<string, object?>? tag = null)
	{
		_listener.SetMeasurementEventCallback<int>((_, measurement, tags, _) =>
		{
			if (tag is null || tags.Contains(tag.Value))
			{
				Interlocked.Add(ref _total, measurement);
			}
		});
		_listener.EnableMeasurementEvents(instrument);
		_listener.Start();
	}

	public int Total => _total;

	public void Dispose() => _listener.Dispose();
}
