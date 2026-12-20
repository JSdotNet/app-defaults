using JSdotNet.Results;
using Microsoft.Extensions.Logging;

namespace Company.Product.Core;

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
