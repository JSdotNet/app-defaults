using Company.Product.Items.Domain;

namespace Company.Product.Items;

/// <summary>Port for the Item aggregate, for commands; implemented in Storage/.</summary>
public interface IItemRepository
{
    Task<Item?> GetByIdAsync(Guid id, CancellationToken ct);

    Task AddAsync(Item item, CancellationToken ct);

    /// <summary>
    /// Saves the changes made to <paramref name="item"/>; <see langword="false"/> when another write
    /// changed it after it was read (ADR 0005).
    /// </summary>
    Task<bool> SaveAsync(Item item, CancellationToken ct);
}
