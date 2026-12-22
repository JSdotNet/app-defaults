using Microsoft.EntityFrameworkCore;

namespace JSdotNet.UnitOfWork;

/// <summary>
/// The DbContext a module's queries read through IReadOnly{T} (ADR 0005): it tracks nothing and refuses to save. A
/// module derives <c>{Module}ReadDbContext</c> from it and applies the same model as its writing DbContext;
/// migrations come from the writing one only.
/// </summary>
/// <param name="options">The options of the derived context.</param>
public abstract class ReadOnlyDbContext(DbContextOptions options) : DbContext(options)
{
    private const string NeverSaves = "A read-only DbContext never saves; a command saves through its unit of work.";

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        base.OnConfiguring(optionsBuilder);
    }

    /// <summary>Refuses: a read-only context never saves.</summary>
    /// <param name="acceptAllChangesOnSuccess">Ignored.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public sealed override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException(NeverSaves);

    /// <summary>Refuses: a read-only context never saves.</summary>
    /// <param name="acceptAllChangesOnSuccess">Ignored.</param>
    /// <param name="cancellationToken">Ignored.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public sealed override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(NeverSaves);
}
