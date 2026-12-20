using JSdotNet.Domain.Rules;

namespace Company.Product.Items.Domain;

/// <summary>
/// The invariants an <see cref="Item"/> enforces, each a named rule (chapter 08, Rules and results):
/// the id is the error code a violation returns and the key the test that proves it names.
/// </summary>
public static class ItemRules
{
    public static readonly Guard<string> NameIsRequiredAndBounded = Rule.Guard<string>(
        "modulecontext.item.name-is-required-and-bounded",
        static name => !string.IsNullOrWhiteSpace(name) && name.Length <= Item.MaxNameLength,
        $"Name is required and at most {Item.MaxNameLength} characters.");
}
