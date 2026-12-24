using JSdotNet.Domain.Entities;
using JSdotNet.Results;

namespace JSdotNet.UnitOfWork;

/// <summary>
/// The work of one command; a module declares its own port, <c>I{Module}UnitOfWork : IUnitOfWork</c>, and
/// implements it over its own DbContext (ADR 0005). The command handler ends with
/// <see cref="SaveChangesAsync"/>; nothing commits for it.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>A repository hands over each aggregate it loads or adds; a later version replaces an earlier one.</summary>
    /// <param name="aggregate">The aggregate loaded or added.</param>
    void Track(IVersionedAggregateRoot aggregate);

    /// <summary>
    /// Hands the events of the tracked aggregates to their handlers, then writes every change in one save:
    /// its own transaction, or the one <see cref="InTransactionAsync{T}"/> opened. A refused event handler
    /// writes nothing; a write another one changed first is a <see cref="ErrorType.Conflict"/>.
    /// </summary>
    /// <remarks>
    /// Each event is dispatched once, also when a later version of an immutable aggregate still carries it, and
    /// after a save that failed it is not dispatched again. Only a step <see cref="InTransactionAsync{T}"/> rolled
    /// back dispatches again when it runs again, for the aggregates it loaded itself.
    /// </remarks>
    /// <param name="ct">Cancels the save.</param>
    Task<Result> SaveChangesAsync(CancellationToken ct);

    /// <summary>
    /// Runs several handlers of this module in one transaction: every <see cref="SaveChangesAsync"/> inside
    /// <paramref name="work"/> joins it. Commits when <paramref name="work"/> returns Ok, rolls back on a
    /// Failure or an exception; inside an open transaction it joins that one.
    /// </summary>
    /// <typeparam name="T">The value the work returns.</typeparam>
    /// <param name="work">The handlers to run, given the token to pass on.</param>
    /// <param name="ct">Cancels the work.</param>
    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct);
}

/// <summary>The unit of work of a module with a <see cref="DurableAttribute"/> event handler.</summary>
public interface IOutboxUnitOfWork : IUnitOfWork
{
    /// <summary>The module's outbox, saved with the command.</summary>
    IOutbox Outbox { get; }
}
