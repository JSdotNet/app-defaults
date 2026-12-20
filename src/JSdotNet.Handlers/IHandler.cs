using JSdotNet.Results;

namespace JSdotNet.Handlers;

/// <summary>
/// What a command and a query handler share, so one decorator serves both. Callers inject
/// <see cref="ICommandHandler{TCommand, TResult}"/> or <see cref="IQueryHandler{TQuery, TResult}"/>,
/// never this interface.
/// </summary>
/// <typeparam name="TRequest">The command or query.</typeparam>
/// <typeparam name="TResult">The value a successful call returns.</typeparam>
public interface IHandler<in TRequest, TResult>
{
    /// <summary>Handles <paramref name="request"/>: the value, or the <see cref="Failure"/> that refused it.</summary>
    /// <param name="request">The command or query.</param>
    /// <param name="ct">Cancels the call.</param>
    Task<Result<TResult>> Handle(TRequest request, CancellationToken ct);
}

/// <summary>Handles one command, inside the handler pipeline and without a mediator (ADR 0007).</summary>
/// <typeparam name="TCommand">The command.</typeparam>
/// <typeparam name="TResult">The value a successful command returns.</typeparam>
public interface ICommandHandler<in TCommand, TResult> : IHandler<TCommand, TResult>;

/// <summary>Handles one query, inside the handler pipeline and without a mediator (ADR 0007).</summary>
/// <typeparam name="TQuery">The query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
public interface IQueryHandler<in TQuery, TResult> : IHandler<TQuery, TResult>;
