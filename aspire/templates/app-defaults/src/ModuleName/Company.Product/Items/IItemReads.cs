using Company.Product.Items.Queries;

namespace Company.Product.Items;

/// <summary>Read port for queries: each method returns the response of the use case that asks (ADR 0005).</summary>
public interface IItemReads
{
    Task<GetItemById.Response?> GetByIdAsync(Guid id, CancellationToken ct);
}
