using System.Data.Common;
using JSdotNet.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace JSdotNet.UnitOfWork;

/// <summary>
/// One transaction for every module of a host that shares its database (ADR 0005a). Registered scoped, with
/// one <see cref="DbConnection"/> per scope that every module's DbContext is built on. The unit of work of the
/// module that owns a step opens it through <see cref="RunAsync{T}"/>; every other module's unit of work joins
/// it through <see cref="Enlist"/> before it saves.
/// </summary>
public sealed class SharedTransaction
{
    private readonly List<(DbContext Context, Action Reset)> _enlisted = [];
    private DbTransaction? _current;
    private int _depth;

    /// <summary>Whether a step holds the transaction open.</summary>
    public bool IsOpen => _current is not null;

    /// <summary>
    /// Runs <paramref name="work"/> in one transaction on <paramref name="owner"/>'s connection: commits when it
    /// returns Ok, rolls back on a Failure or an exception. Inside an open transaction it joins that one behind a
    /// savepoint, so a Failure or an exception of the inner step undoes only its own writes. The owner's
    /// execution strategy may run the whole step again; every module that took part is reset first, and after a
    /// step that did not commit.
    /// </summary>
    /// <typeparam name="T">The value the work returns.</typeparam>
    /// <param name="owner">The DbContext of the module that owns the step.</param>
    /// <param name="reset">Clears the owner's unit of work before a retry.</param>
    /// <param name="work">The handlers to run, given the token to pass on.</param>
    /// <param name="ct">Cancels the work.</param>
    public Task<Result<T>> RunAsync<T>(
        DbContext owner, Action reset, Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(reset);
        ArgumentNullException.ThrowIfNull(work);

        if (_current is not null)
        {
            var joined = _enlisted.Count;
            Enlist(owner, reset);
            return RunJoinedAsync(_current, joined, work, ct); // an outer step opened it
        }

        return RunOwnedAsync(owner, reset, work, ct);
    }

    /// <summary>
    /// Joins <paramref name="context"/> to the open transaction; does nothing when none is open. Call it before
    /// every save of a unit of work that may run inside another module's step.
    /// </summary>
    /// <param name="context">The module's DbContext, built on the scope's shared connection.</param>
    /// <param name="reset">Clears the module's unit of work before the step runs again.</param>
    /// <exception cref="InvalidOperationException"><paramref name="context"/> is on another connection.</exception>
    public void Enlist(DbContext context, Action reset)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reset);

        if (_current is null || _enlisted.Exists(entry => ReferenceEquals(entry.Context, context)))
        {
            return;
        }

        if (!ReferenceEquals(context.Database.GetDbConnection(), _current.Connection))
        {
            throw new InvalidOperationException(
                $"{context.GetType().Name} is on a connection of its own, so it cannot share the transaction; " +
                "build every module's DbContext on the scope's shared DbConnection, or use a durable handler.");
        }

        context.Database.UseTransaction(_current);
        _enlisted.Add((context, reset));
    }

    private async Task<Result<T>> RunOwnedAsync<T>(
        DbContext owner, Action reset, Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct)
    {
        try
        {
            return await owner.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
            {
                ResetAll(); // a retry starts every module from nothing
                owner.ChangeTracker.Clear();
                reset();
                await using var transaction = await owner.Database.BeginTransactionAsync(token);
                _current = transaction.GetDbTransaction();
                _enlisted.Add((owner, reset));
                var committed = false;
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
                    _current = null;
                    await LeaveAsync(owner);
                    if (!committed)
                    {
                        ResetAll(); // no module keeps what the rolled-back step tracked
                    }
                }
            }, ct);
        }
        finally
        {
            _enlisted.Clear();
        }
    }

    // A module that joined during the inner step is reset with its savepoint; one that was in the outer step
    // before keeps its tracker, since the outer step's own writes are still in it.
    private async Task<Result<T>> RunJoinedAsync<T>(
        DbTransaction transaction, int joined, Func<CancellationToken, Task<Result<T>>> work, CancellationToken ct)
    {
        var savepoint = $"jsdotnet_step_{++_depth}";
        await transaction.SaveAsync(savepoint, ct);
        try
        {
            var result = await work(ct);
            if (result is Failure)
            {
                await transaction.RollbackAsync(savepoint, ct);
                await LeaveFromAsync(joined);
            }
            else
            {
                await transaction.ReleaseAsync(savepoint, ct);
            }

            return result;
        }
        catch
        {
            await transaction.RollbackAsync(savepoint, CancellationToken.None);
            await LeaveFromAsync(joined);
            throw;
        }
        finally
        {
            _depth--;
        }
    }

    // Every module but the owner lets go of the finished transaction; the owner's is disposed with it.
    private async Task LeaveAsync(DbContext owner)
    {
        foreach (var (context, _) in _enlisted)
        {
            if (!ReferenceEquals(context, owner) && context.Database.CurrentTransaction is not null)
            {
                await context.Database.UseTransactionAsync(null);
            }
        }
    }

    private async Task LeaveFromAsync(int joined)
    {
        foreach (var (context, reset) in _enlisted[joined..])
        {
            await context.Database.UseTransactionAsync(null);
            context.ChangeTracker.Clear();
            reset();
        }

        _enlisted.RemoveRange(joined, _enlisted.Count - joined);
    }

    private void ResetAll()
    {
        foreach (var (context, reset) in _enlisted)
        {
            context.ChangeTracker.Clear();
            reset();
        }

        _enlisted.Clear();
    }
}
