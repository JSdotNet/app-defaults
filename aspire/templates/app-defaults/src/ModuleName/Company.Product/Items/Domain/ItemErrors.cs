using JSdotNet.Results;

namespace Company.Product.Items.Domain;

/// <summary>
/// The reasons an <see cref="Item"/> use case refuses that are not invariants; an invariant's error
/// comes from its rule in <see cref="ItemRules"/>. The code is stable, the message is for a person.
/// </summary>
public static class ItemErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "modulecontext.item.not-found", "The item does not exist.");

    public static readonly Error Stale = Error.Conflict(
        "modulecontext.item.stale-version", "The item changed after it was read; read it again and retry.");
}
