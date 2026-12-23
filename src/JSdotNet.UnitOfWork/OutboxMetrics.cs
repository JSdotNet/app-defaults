using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace JSdotNet.UnitOfWork;

/// <summary>What a module's outbox still holds (<see cref="IOutbox.BacklogAsync"/>).</summary>
/// <param name="Pending">Rows not yet completed or given up on, due or waiting for a retry.</param>
/// <param name="OldestSince">When the oldest of them was written, or null when there is none.</param>
public sealed record OutboxBacklog(int Pending, DateTimeOffset? OldestSince);

/// <summary>
/// The outbox dispatcher's instruments (ADR 0012), on the <see cref="UnitOfWorkTelemetry.Name"/> meter, each
/// tagged with the durable handler: rows handled by outcome, how long a handler took, and the backlog.
/// </summary>
public sealed class OutboxMetrics : IDisposable
{
    /// <summary>The <c>outcome</c> of a row that completed.</summary>
    public const string Completed = "completed";

    /// <summary>The <c>outcome</c> of a row that failed and waits for its next attempt.</summary>
    public const string Retried = "retried";

    /// <summary>The <c>outcome</c> of a row that failed its last attempt.</summary>
    public const string GaveUp = "gave_up";

    private readonly Meter? _owned; // created here without a factory, so disposed here
    private readonly Counter<long> _handled;
    private readonly Histogram<double> _duration;
    private readonly Gauge<int> _pending;
    private readonly Gauge<double> _oldestAge;

    /// <summary>Creates the instruments on a meter from <paramref name="meters"/>, or on a meter of its own without one.</summary>
    /// <param name="meters">The host's meter factory.</param>
    public OutboxMetrics(IMeterFactory? meters)
    {
        Meter meter;
        if (meters is null)
        {
            meter = _owned = new Meter(UnitOfWorkTelemetry.Name);
        }
        else
        {
            meter = meters.Create(UnitOfWorkTelemetry.Name); // the factory owns and disposes it
        }

        _handled = meter.CreateCounter<long>("jsdotnet.outbox.handled", unit: "{row}",
            description: "Outbox rows a durable handler ran, by outcome");
        _duration = meter.CreateHistogram<double>("jsdotnet.outbox.duration", unit: "s",
            description: "How long a durable handler took on one row");
        _pending = meter.CreateGauge<int>("jsdotnet.outbox.pending", unit: "{row}",
            description: "Outbox rows not yet completed or given up on");
        _oldestAge = meter.CreateGauge<double>("jsdotnet.outbox.oldest_age", unit: "s",
            description: "Age of the oldest pending outbox row");
    }

    /// <summary>Disposes the meter when this class created it without a factory.</summary>
    public void Dispose() => _owned?.Dispose();

    /// <summary>A durable handler finished one row.</summary>
    /// <param name="handler">The handler's class name.</param>
    /// <param name="outcome"><see cref="Completed"/>, <see cref="Retried"/> or <see cref="GaveUp"/>.</param>
    /// <param name="elapsed">How long the handler took.</param>
    public void Handled(string handler, string outcome, TimeSpan elapsed)
    {
        _handled.Add(1, new("handler", handler), new("outcome", outcome));
        _duration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("handler", handler));
    }

    /// <summary>The handler's backlog, read after the dispatcher drained its due rows.</summary>
    /// <param name="handler">The handler's class name.</param>
    /// <param name="backlog">What the outbox still holds for it.</param>
    /// <param name="now">The current time.</param>
    public void Backlog(string handler, OutboxBacklog backlog, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(backlog);
        var tag = new KeyValuePair<string, object?>("handler", handler);
        _pending.Record(backlog.Pending, tag);
        _oldestAge.Record(backlog.OldestSince is { } since ? Math.Max(0, (now - since).TotalSeconds) : 0, tag);
    }
}
