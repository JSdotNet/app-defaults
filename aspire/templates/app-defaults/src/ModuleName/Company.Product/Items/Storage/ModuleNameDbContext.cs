using Company.Product.Items.Domain;
using Microsoft.EntityFrameworkCore;

namespace Company.Product.Items.Storage;

/// <summary>The ModuleName module's own schema; no other module reads its tables (ADR 0005).</summary>
public sealed class ModuleNameDbContext(DbContextOptions<ModuleNameDbContext> options) : DbContext(options)
{
    public const string Schema = "modulename";

    public DbSet<Item> Items => Set<Item>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ModuleNameDbContext).Assembly);
    }
}
