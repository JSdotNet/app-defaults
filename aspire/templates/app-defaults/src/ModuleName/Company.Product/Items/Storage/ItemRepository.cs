using Company.Product.Items.Domain;
using Microsoft.EntityFrameworkCore;

namespace Company.Product.Items.Storage;

/// <summary>
/// Writes inside the transaction <see cref="ModuleNameUnitOfWork"/> opened on the same DbContext, and
/// commits nothing. <see cref="Item"/> raises no events; the repository of an aggregate that does
/// hands each one it saved to <see cref="ModuleNameUnitOfWork.Track"/> (ADR 0005).
/// </summary>
internal sealed class ItemRepository(ModuleNameDbContext db) : IItemRepository
{
    public Task<Item?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Items.SingleOrDefaultAsync(item => item.Id == id, ct);

    public async Task AddAsync(Item item, CancellationToken ct)
    {
        db.Items.Add(item);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> SaveAsync(Item item, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // ADR 0005: another write moved Version on after this item was read.
            return false;
        }
    }
}
