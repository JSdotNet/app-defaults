using Company.Product.Contracts.Items;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;

namespace Company.Product.Items.Domain;

/// <summary>The module's sample aggregate; replace it with the first real one.</summary>
public sealed class Item : IAggregateRoot
{
    public const int MaxNameLength = 200;

    private Item(Guid id, string name, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Concurrency token (ADR 0005): every change increments it, the client sends back the value it
    /// read, and a stale value becomes <see cref="ItemErrors.Stale"/>.
    /// </summary>
    public int Version { get; private set; }

    public static Result<Item> Create(string name, DateTimeOffset now)
    {
        if (ItemRules.NameIsRequiredAndBounded.Enforce(name) is Failure refused)
        {
            return refused;
        }

        return new Item(Guid.CreateVersion7(now), name.Trim(), now);
    }

    /// <summary>Renames the item when the version in <paramref name="spec"/> is the version it holds.</summary>
    public Result<Item> Rename(IRenameItemSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        // Not a named rule: a stale version is no invariant of the item, which is valid either way.
        // It is a race between two writers that persistence settles (ADR 0005), so it stays a
        // conflict (409); a Guard's validation error would tell the client its input was wrong (400).
        if (spec.Version != Version)
        {
            return ItemErrors.Stale;
        }

        if (ItemRules.NameIsRequiredAndBounded.Enforce(spec.Name) is Failure refused)
        {
            return refused;
        }

        Name = spec.Name.Trim();
        Version++;
        return this;
    }
}
