using JSdotNet.Results;

namespace Company.Product.Core;

/// <summary>
/// What a command and a query handler share, so one decorator serves both. Callers inject
/// <see cref="ICommandHandler{TCommand, TResult}"/> or <see cref="IQueryHandler{TQuery, TResult}"/>.
/// </summary>
public interface IHandler<in TRequest, TResult>
{
    Task<Result<TResult>> Handle(TRequest request, CancellationToken ct);
}

/// <summary>Handles one command, inside the handler pipeline and without a mediator (ADR 0007).</summary>
public interface ICommandHandler<in TCommand, TResult> : IHandler<TCommand, TResult>;

/// <summary>Handles one query, inside the handler pipeline and without a mediator (ADR 0007).</summary>
public interface IQueryHandler<in TQuery, TResult> : IHandler<TQuery, TResult>;
