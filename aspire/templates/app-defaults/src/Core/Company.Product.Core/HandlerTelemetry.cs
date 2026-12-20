using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Company.Product.Core;

/// <summary>The pipeline's ActivitySource and log messages; ServiceDefaults exports it by the prefix of its name.</summary>
public static partial class HandlerTelemetry
{
    public const string Name = "Company.Product.Handlers";

    internal static readonly ActivitySource ActivitySource = new(Name);

    [LoggerMessage(Level = LogLevel.Information, Message = "{UseCase} failed with {ErrorIds}")]
    internal static partial void Refused(ILogger logger, string useCase, string errorIds);

    [LoggerMessage(Level = LogLevel.Error, Message = "The handler threw")]
    internal static partial void Failed(ILogger logger, Exception exception);
}
