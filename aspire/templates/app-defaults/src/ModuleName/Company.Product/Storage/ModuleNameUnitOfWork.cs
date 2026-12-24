using JSdotNet.Handlers;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.EntityFrameworkCore;

namespace Company.Product.Storage;

/// <summary>The work of one command over the module's DbContext; the handler saves it (ADR 0005).</summary>
internal sealed class ModuleNameUnitOfWork(ModuleNameDbContext db, DomainEventDispatcher events) : IModuleNameUnitOfWork
{
    private static readonly Error _stale = Error.Conflict(
        "modulename.stale-version", "The data changed after it was read; read it again and retry.");

    private readonly HashSet<IVersionedAggregateRoot> _tracked = []; // equal by type and id
    private readonly HashSet<IDomainEvent> _dispatched = new(ReferenceEqualityComparer.Instance); // by instance, not by value

    public void Track(IVersionedAggregateRoot aggregate)
    {
        _tracked.Remove(aggregate);
        _tracked.Add(aggregate);
    }

    public async Task<Result> SaveChangesAsync(CancellationToken ct)
    {
        while (DequeueEvents() is { Count: > 0 } raised) // a reaction may raise more
        {
            if (await events.DispatchAsync(raised, outbox: null, ct) is Failure refused) // no [Durable] handler yet, so no outbox
            {
                return refused; // nothing was written
            }
        }

        try
        {
            await db.SaveChangesAsync(ct); // one transaction of its own, or joins InTransactionAsync's
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return _stale;
        }
    }

    public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return work(ct); // an outer handler opened it
        }

        return db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retry starts from nothing
            Reset();
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result is Failure)
            {
                await transaction.RollbackAsync(token);
            }
            else
            {
                await transaction.CommitAsync(token);
            }

            return result;
        }, ct);
    }

    // An immutable aggregate keeps its events, and so does the version built from it. The cleared copy cannot
    // take its place in _tracked: EF Core knows only the instance the repository staged.
    private List<IDomainEvent> DequeueEvents() =>
        [.. _tracked.SelectMany(aggregate => aggregate.DequeueEvents().Events).Where(_dispatched.Add)];

    private void Reset()
    {
        _tracked.Clear();
        _dispatched.Clear();
    }
}
