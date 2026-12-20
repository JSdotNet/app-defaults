using System.Diagnostics;
using JSdotNet.Results;
using JSdotNet.Validation;
using Microsoft.Extensions.Logging;

namespace JSdotNet.Handlers;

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

/// <summary>
/// Checks the attributes on the command or query before anything loads. A type without
/// <c>[ValidatableType]</c> is skipped without a word.
/// </summary>
internal sealed class ValidationDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, IServiceProvider services)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct) =>
        await CommandValidator.ValidateAsync(request, services, ct) is Failure invalid
            ? invalid
            : await inner.Handle(request, ct);
}

/// <summary>Logs an unexpected exception and turns it into a failure without its detail; a cancelled call stays cancelled.</summary>
internal sealed class ErrorsDecorator<TRequest, TResult>(
    IHandler<TRequest, TResult> inner, ILogger<ErrorsDecorator<TRequest, TResult>> logger)
    : ICommandHandler<TRequest, TResult>, IQueryHandler<TRequest, TResult>
{
    public async Task<Result<TResult>> Handle(TRequest request, CancellationToken ct)
    {
        try
        {
            return await inner.Handle(request, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            HandlerTelemetry.Failed(logger, exception);
            return Error.Unexpected("app.unexpected", "Something went wrong. Try again later.");
        }
    }
}
