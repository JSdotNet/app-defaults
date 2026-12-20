using JSdotNet.Results;
using JSdotNet.Validation;

namespace Company.Product.Core;

/// <summary>
/// Checks the attributes on the command or query before anything loads. A type without
/// <c>[ValidatableType]</c> would be skipped without a word; the architecture tests refuse one.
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
