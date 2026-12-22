using Company.Product.Storage;
using Microsoft.EntityFrameworkCore;
using Company.Product.Items.Queries;

namespace Company.Product.Items.Storage;

internal sealed class ItemReads(ModuleNameDbContext db) : IItemReads
{
    public Task<GetItemById.Response?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Items
            .Where(item => item.Id == id)
            .Select(item => new GetItemById.Response(item.Id, item.Name, item.CreatedAt, item.Version))
            .SingleOrDefaultAsync(ct);
}
