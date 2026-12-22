using JSdotNet.Results;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace JSdotNet.UnitOfWork.UnitTests;

public sealed class Row
{
    public int Id { get; set; }

    public string Name { get; set; } = "";
}

// Two modules' contexts over one database: each maps a table of its own.
public sealed class OrdersDb(DbContextOptions<OrdersDb> options) : DbContext(options)
{
    public DbSet<Row> Orders => Set<Row>();
}

public sealed class StockDb(DbContextOptions<StockDb> options) : DbContext(options)
{
    public DbSet<Row> Stock => Set<Row>();
}

public sealed class OrdersReadDb(DbContextOptions<OrdersReadDb> options) : ReadOnlyDbContext(options)
{
    public IQueryable<Row> Orders => Set<Row>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Row>().ToTable("Orders");
}

public sealed class TransientException() : Exception("transient");

// Runs the step a second time after a TransientException, as a provider's retrying strategy would.
public sealed class RetryOnce(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
{
    protected override bool ShouldRetryOn(Exception exception) => exception is TransientException;
}

public sealed class SharedTransactionTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly SharedTransaction _transaction = new();
    private OrdersDb _orders = null!;
    private StockDb _stock = null!;

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        _orders = new(new DbContextOptionsBuilder<OrdersDb>().UseSqlite(_connection).Options);
        _stock = new(new DbContextOptionsBuilder<StockDb>().UseSqlite(_connection).Options);
        await _orders.Database.ExecuteSqlRawAsync("CREATE TABLE Orders (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
        await _orders.Database.ExecuteSqlRawAsync("CREATE TABLE Stock (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
    }

    public async ValueTask DisposeAsync()
    {
        await _orders.DisposeAsync();
        await _stock.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The step: an order in one module, a reservation in the other, then the outcome.
    private Task<Result<int>> Step(Func<Result<int>> outcome) =>
        _transaction.RunAsync(_orders, () => { }, async ct =>
        {
            _orders.Orders.Add(new Row { Name = "order" });
            await _orders.SaveChangesAsync(ct);

            _transaction.Enlist(_stock, () => { });
            _stock.Stock.Add(new Row { Name = "reserved" });
            await _stock.SaveChangesAsync(ct);
            return outcome();
        }, Ct);

    private async Task<(int Orders, int Stock)> CountAsync()
    {
        await using var fresh = new OrdersDb(new DbContextOptionsBuilder<OrdersDb>().UseSqlite(_connection).Options);
        var orders = await fresh.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Orders").SingleAsync(Ct);
        var stock = await fresh.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Stock").SingleAsync(Ct);
        return (orders, stock);
    }

    [Fact]
    public async Task Both_modules_commit_together()
    {
        var result = await Step(() => 1);

        Assert.IsType<Ok<int>>(result.Value);
        Assert.Equal((1, 1), await CountAsync());
        Assert.False(_transaction.IsOpen);
        Assert.Null(_stock.Database.CurrentTransaction);
    }

    [Fact]
    public async Task A_failure_rolls_back_both_modules()
    {
        var result = await Step(() => Error.Conflict("stock.none-left", "None left."));

        Assert.IsType<Failure>(result.Value);
        Assert.Equal((0, 0), await CountAsync());
    }

    [Fact]
    public async Task An_exception_rolls_back_both_modules()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(() => throw new InvalidOperationException("boom")));

        Assert.Equal((0, 0), await CountAsync());
        Assert.False(_transaction.IsOpen);
    }

    [Fact]
    public async Task An_inner_step_joins_the_outer_one()
    {
        var result = await _transaction.RunAsync(_orders, () => { }, async ct =>
        {
            var inner = await Step(() => 1);
            return inner is Ok<int> ? Error.Validation("orders.later", "A later step refused.") : inner;
        }, Ct);

        Assert.IsType<Failure>(result.Value);
        Assert.Equal((0, 0), await CountAsync());
    }

    [Fact]
    public async Task An_inner_failure_undoes_only_the_inner_step()
    {
        var result = await _transaction.RunAsync(_orders, () => { }, async ct =>
        {
            _orders.Orders.Add(new Row { Name = "outer" });
            await _orders.SaveChangesAsync(ct);
            var inner = await _transaction.RunAsync(_stock, () => { }, async innerCt =>
            {
                _stock.Stock.Add(new Row { Name = "reserved" });
                await _stock.SaveChangesAsync(innerCt);
                return (Result<int>)Error.Conflict("stock.none-left", "None left.");
            }, ct);
            return inner is Failure ? 1 : inner;
        }, Ct);

        Assert.IsType<Ok<int>>(result.Value);
        Assert.Equal((1, 0), await CountAsync());
        Assert.Empty(_stock.ChangeTracker.Entries());
    }

    [Fact]
    public async Task A_failed_step_leaves_no_module_tracking_its_rows()
    {
        var stockResets = 0;
        await _transaction.RunAsync(_orders, () => { }, async ct =>
        {
            _transaction.Enlist(_stock, () => stockResets++);
            _stock.Stock.Add(new Row { Name = "reserved" });
            await _stock.SaveChangesAsync(ct);
            return (Result<int>)Error.Conflict("orders.refused", "Refused.");
        }, Ct);

        Assert.Empty(_stock.ChangeTracker.Entries());
        Assert.Equal(1, stockResets);

        await Step(() => 1);
        Assert.Equal((1, 1), await CountAsync());
    }

    [Fact]
    public async Task A_retry_resets_every_module_and_commits_once()
    {
        await using var orders = new OrdersDb(new DbContextOptionsBuilder<OrdersDb>()
            .UseSqlite(_connection, sqlite => sqlite.ExecutionStrategy(dependencies => new RetryOnce(dependencies))).Options);
        var (attempts, ownerResets, stockResets) = (0, 0, 0);

        var result = await _transaction.RunAsync<int>(orders, () => ownerResets++, async ct =>
        {
            orders.Orders.Add(new Row { Name = "order" });
            await orders.SaveChangesAsync(ct);
            _transaction.Enlist(_stock, () => stockResets++);
            _stock.Stock.Add(new Row { Name = "reserved" });
            await _stock.SaveChangesAsync(ct);
            return ++attempts == 1 ? throw new TransientException() : (Result<int>)1;
        }, Ct);

        Assert.IsType<Ok<int>>(result.Value);
        Assert.Equal(2, attempts);
        Assert.Equal((1, 1), await CountAsync());
        Assert.Equal(1, stockResets);
        Assert.True(ownerResets >= 2);
    }

    [Fact]
    public void Enlisting_outside_a_step_does_nothing()
    {
        _transaction.Enlist(_stock, () => { });

        Assert.Null(_stock.Database.CurrentTransaction);
    }

    [Fact]
    public async Task A_context_on_its_own_connection_cannot_join()
    {
        await using var other = new SqliteConnection("Data Source=:memory:");
        await using var elsewhere = new StockDb(new DbContextOptionsBuilder<StockDb>().UseSqlite(other).Options);

        var result = _transaction.RunAsync(_orders, () => { }, ct =>
        {
            _transaction.Enlist(elsewhere, () => { });
            return Task.FromResult<Result<int>>(1);
        }, Ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => result);
    }

    [Fact]
    public async Task A_read_only_context_tracks_nothing_and_never_saves()
    {
        _orders.Orders.Add(new Row { Name = "order" });
        await _orders.SaveChangesAsync(Ct);
        await using var reads = new OrdersReadDb(new DbContextOptionsBuilder<OrdersReadDb>().UseSqlite(_connection).Options);

        var row = await reads.Orders.SingleAsync(Ct);

        Assert.Equal("order", row.Name);
        Assert.Empty(reads.ChangeTracker.Entries());
        Assert.Throws<InvalidOperationException>(() => reads.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => reads.SaveChangesAsync(Ct));
    }
}
