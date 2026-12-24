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

        var reset = RestorePoint();
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            reset(); // every attempt starts from nothing
            var committed = false;
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            try
            {
                var result = await work(token);
                if (result is Failure)
                {
                    await transaction.RollbackAsync(token);
                }
                else
                {
                    await transaction.CommitAsync(token);
                    committed = true;
                }

                return result;
            }
            finally
            {
                if (!committed)
                {
                    reset(); // nothing of the rolled-back step is left for a later save
                }
            }
        }, ct);
    }

    // An immutable aggregate keeps its events, and a later version built from it still carries them, so what was
    // dispatched is remembered; a mutable one is emptied and answers only new events.
    private List<IDomainEvent> DequeueEvents()
    {
        List<IDomainEvent> raised = [];
        foreach (var aggregate in _tracked)
        {
            var (events, cleared) = aggregate.DequeueEvents();
            raised.AddRange(ReferenceEquals(cleared, aggregate) ? events : events.Where(_dispatched.Add));
        }

        return raised;
    }

    // Tracks nothing afterwards, and forgets only the events dispatched since this call: their work was rolled back.
    private Action RestorePoint()
    {
        IDomainEvent[] before = [.. _dispatched];
        return () =>
        {
            db.ChangeTracker.Clear();
            _tracked.Clear();
            _dispatched.Clear();
            _dispatched.UnionWith(before);
        };
    }
}
