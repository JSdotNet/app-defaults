using System.Diagnostics;
using JSdotNet.Results;
using Microsoft.Extensions.Logging;

namespace Company.Product.Core;

/// <summary>One activity and one log scope per call, with the error ids of a failure; never the request itself.</summary>
internal sealed class TracingDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, ILogger<TracingDecorator<TRequest, TResult>> logger)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    private static readonly string _useCase = typeof(TRequest).DeclaringType?.Name ?? typeof(TRequest).Name;
    private static readonly string? _module = typeof(TRequest).Namespace;

    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct)
    {
        using var activity = HandlerTelemetry.ActivitySource.StartActivity(_useCase);
        activity?.SetTag("app.module", _module);
        using var scope = logger.BeginScope(
            new Dictionary<string, object?> { ["Module"] = _module, ["UseCase"] = _useCase });

        var result = await inner.Handle(request, ct);
        if (result is Failure failure)
        {
            var ids = string.Join(",", failure.Errors.Select(error => error.Code));
            activity?.SetTag("app.error.ids", ids);
            if (failure.Error.Type is ErrorType.Unexpected or ErrorType.Failure)
            {
                activity?.SetStatus(ActivityStatusCode.Error, failure.Error.Code);
            }

            HandlerTelemetry.Refused(logger, _useCase, ids);
        }

        return result;
    }
}
