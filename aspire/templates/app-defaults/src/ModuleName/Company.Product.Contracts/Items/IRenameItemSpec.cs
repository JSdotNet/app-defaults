namespace Company.Product.Contracts.Items;

/// <summary>The input of renaming an item; the use case's command implements it (ADR 0004).</summary>
public interface IRenameItemSpec
{
    string Name { get; }

    /// <summary>The version the client read (ADR 0005).</summary>
    int Version { get; }
}
