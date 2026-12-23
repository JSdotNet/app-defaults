using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JSdotNet.UnitOfWork.UnitTests;

public sealed class StockRow
{
    public int Id { get; set; }

    public string Name { get; set; } = "";
}

public sealed class StockReadDb(DbContextOptions<StockReadDb> options) : ReadOnlyDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<StockRow>().ToTable("Stock");
}

public sealed class ReadOnlyTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ServiceProvider _services = null!;

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        await using (var command = _connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Orders (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
                CREATE TABLE Stock (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);
                INSERT INTO Orders VALUES (1, 'order');
                INSERT INTO Stock VALUES (7, 'bolt');
                """;
            await command.ExecuteNonQueryAsync();
        }

        _services = new ServiceCollection()
            .AddDbContext<OrdersReadDb>(o => o.UseSqlite(_connection))
            .AddDbContext<StockReadDb>(o => o.UseSqlite(_connection))
            .AddReadOnly<OrdersReadDb>()
            .AddReadOnly<StockReadDb>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Each_type_is_read_through_the_module_context_that_maps_it()
    {
        await using var scope = _services.CreateAsyncScope();

        var order = await scope.ServiceProvider.GetRequiredService<IReadOnly<Row>>().Query.SingleAsync(TestContext.Current.CancellationToken);
        var stock = await scope.ServiceProvider.GetRequiredService<IReadOnly<StockRow>>().Query.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("order", order.Name);
        Assert.Equal("bolt", stock.Name);
        Assert.Empty(scope.ServiceProvider.GetRequiredService<OrdersReadDb>().ChangeTracker.Entries());
    }

    [Fact]
    public async Task A_type_no_module_maps_is_refused()
    {
        await using var scope = _services.CreateAsyncScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IReadOnly<string>>());

        Assert.Contains("No read-only DbContext maps String", error.Message, StringComparison.Ordinal);
    }
}
