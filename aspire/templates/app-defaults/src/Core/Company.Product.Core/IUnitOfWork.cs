using JSdotNet.Domain.Entities;
using JSdotNet.Results;

namespace Company.Product.Core;

/// <summary>The transaction of one command; a module implements it over its own DbContext in Storage/ (ADR 0005).</summary>
public interface IUnitOfWork
{
    /// <summary>Commits when <paramref name="work"/> returns Ok, rolls back on a Failure or an exception.</summary>
    Task<Result<T>> RunAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct);

    /// <summary>A repository hands over each aggregate it saves; a later version replaces an earlier one.</summary>
    void Track(IVersionedAggregateRoot aggregate);

    /// <summary>The events of the tracked aggregates, once.</summary>
    IReadOnlyList<IDomainEvent> DequeueEvents();
}
