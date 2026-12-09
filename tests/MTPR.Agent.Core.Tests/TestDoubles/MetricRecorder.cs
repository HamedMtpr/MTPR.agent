using System.Diagnostics.Metrics;
using MTPR.Agent.Core.Monitoring;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Collects what the instruments of one telemetry object publish.
/// </summary>
public sealed class MetricRecorder : IDisposable
{
    private readonly MeterListener listener = new();

    public MetricRecorder(AgentTelemetry telemetry)
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (ReferenceEquals(instrument.Meter, telemetry.Meter))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => record(instrument, value, tags));
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => record(instrument, value, tags));
        listener.Start();
    }

    public List<Measurement> Measurements { get; } = [];

    public IReadOnlyList<Measurement> Of(string instrument) => [.. Measurements.Where(measurement => measurement.Instrument == instrument)];

    public void Dispose() => listener.Dispose();

    private void record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        Dictionary<string, string> values = [];

        foreach (var tag in tags)
        {
            values[tag.Key] = tag.Value?.ToString() ?? string.Empty;
        }

        lock (Measurements)
        {
            Measurements.Add(new(instrument.Name, value, values));
        }
    }

    public sealed record Measurement(string Instrument, double Value, IReadOnlyDictionary<string, string> Tags);
}
