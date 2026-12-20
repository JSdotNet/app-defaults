using JSdotNet.Results;

namespace Company.Product.Core;

/// <summary>Runs a command in one transaction of its module's unit of work.</summary>
internal sealed class UnitOfWorkDecorator<TUnitOfWork, TCommand, TResult>(
    IHandler<TCommand, TResult> inner, TUnitOfWork unitOfWork)
    : ICommandHandler<TCommand, TResult>
    where TUnitOfWork : class, IUnitOfWork
{
    public Task<Result<TResult>> Handle(TCommand request, CancellationToken ct) =>
        unitOfWork.RunAsync(token => inner.Handle(request, token), ct);
}
