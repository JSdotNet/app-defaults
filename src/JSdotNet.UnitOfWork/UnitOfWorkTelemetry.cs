using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JSdotNet.UnitOfWork;

/// <summary>The outbox dispatcher's <see cref="ActivitySource"/> and log messages.</summary>
public static partial class UnitOfWorkTelemetry
{
    /// <summary>The name of the <see cref="ActivitySource"/>; ServiceDefaults adds it to the tracing sources.</summary>
    public const string Name = "JSdotNet.UnitOfWork";

    internal static readonly ActivitySource ActivitySource = new(Name);

    [LoggerMessage(Level = LogLevel.Error, Message = "The durable handler threw")]
    internal static partial void Failed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Handler} gave up on outbox message {MessageId}: {ErrorId}")]
    internal static partial void GaveUp(ILogger logger, string handler, long messageId, string errorId);
}
