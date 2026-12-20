using Company.Product.Items.Domain;

namespace Company.Product.Items;

/// <summary>
/// Port for the Item aggregate, for commands; implemented in Storage/. It writes nothing: the handler
/// saves through the unit of work (ADR 0005).
/// </summary>
public interface IItemRepository
{
    Task<Item?> GetByIdAsync(Guid id, CancellationToken ct);

    void Add(Item item);
}
