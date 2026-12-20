using Company.Product.Core;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;
using Microsoft.EntityFrameworkCore;

namespace Company.Product.Items.Storage;

/// <summary>The one transaction the handler pipeline runs a command in (ADR 0005).</summary>
internal sealed class ModuleNameUnitOfWork(ModuleNameDbContext db) : IUnitOfWork
{
    private readonly HashSet<IVersionedAggregateRoot> _tracked = []; // equal by type and id

    public Task<Result<T>> RunAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retry starts from nothing
            _tracked.Clear();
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

    public void Track(IVersionedAggregateRoot aggregate)
    {
        _tracked.Remove(aggregate);
        _tracked.Add(aggregate);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        List<IDomainEvent> events = [.. _tracked.SelectMany(aggregate => aggregate.DequeueEvents().Events)];
        _tracked.Clear();
        return events;
    }
}
