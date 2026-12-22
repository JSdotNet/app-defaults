using Company.Product.Items.Domain;
using Company.Product.Storage;
using Microsoft.EntityFrameworkCore;

namespace Company.Product.Items.Storage;

/// <summary>
/// Loads and adds items on the DbContext <see cref="ModuleNameUnitOfWork"/> saves, and writes nothing
/// itself. <see cref="Item"/> raises no events; the repository of an aggregate that does hands each one
/// it loads or adds to <see cref="ModuleNameUnitOfWork.Track"/> (ADR 0005).
/// </summary>
internal sealed class ItemRepository(ModuleNameDbContext db) : IItemRepository
{
    public Task<Item?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Items.SingleOrDefaultAsync(item => item.Id == id, ct);

    public void Add(Item item) => db.Items.Add(item);
}
