using System.Diagnostics.Metrics;

namespace Laraue.Apps.RealEstate.IntegrationTests;

/// <summary>
/// Takes what the instruments of one meter report, by name and tags (without the source tag).
/// </summary>
public sealed class MetricsCollector : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly Dictionary<string, double> _values = new();

    public MetricsCollector(string meterName)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == meterName)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>(Record);
        _listener.SetMeasurementEventCallback<int>((i, v, t, s) => Record(i, v, t, s));
        _listener.SetMeasurementEventCallback<double>((i, v, t, s) => Record(i, v, t, s));
        _listener.Start();
    }

    private void Record<T>(Instrument instrument, T value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
        where T : struct
    {
        var key = instrument.Name + string.Concat(tags.ToArray()
            .Where(x => x.Key != "source")
            .OrderBy(x => x.Key)
            .Select(x => $"|{x.Key}={x.Value}"));
        var number = Convert.ToDouble(value);
        // gauges report the current value, counters add up
        _values[key] = instrument is ObservableGauge<T> ? number : _values.GetValueOrDefault(key) + number;
    }

    /// <summary>
    /// The value of an instrument, for example <c>flats|state=ready</c>, 0 when nothing was reported.
    /// </summary>
    public double Get(string key)
    {
        _listener.RecordObservableInstruments();
        return _values.GetValueOrDefault(key);
    }

    public void Dispose() => _listener.Dispose();
}
