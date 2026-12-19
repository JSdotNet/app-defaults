using JSdotNet.Results;

namespace Company.Product.DomainModels;

/// <summary>Every reason an <see cref="Item"/> use case refuses; the code is stable, the message is for a person.</summary>
public static class ItemErrors
{
    public static readonly Error NameInvalid = Error.Validation(
        "modulename.item.name-invalid", $"Name is required and at most {Item.MaxNameLength} characters.");

    public static readonly Error NotFound = Error.NotFound(
        "modulename.item.not-found", "The item does not exist.");

    public static readonly Error Stale = Error.Conflict(
        "modulename.item.stale-version", "The item changed after it was read; read it again and retry.");
}
