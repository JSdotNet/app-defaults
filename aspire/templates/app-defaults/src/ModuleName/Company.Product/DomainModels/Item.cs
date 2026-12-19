using Company.Product.Abstractions.DataTransferObjects;
using JSdotNet.Domain.Entities;
using JSdotNet.Results;

namespace Company.Product.DomainModels;

/// <summary>The module's sample aggregate; replace it with the first real one.</summary>
public sealed class Item : IAggregateRoot
{
    public const int MaxNameLength = CreateItemRequest.MaxNameLength;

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

    public static Result<Item> Create(string name, DateTimeOffset now) =>
        IsValidName(name)
            ? new Item(Guid.CreateVersion7(now), name.Trim(), now)
            : ItemErrors.NameInvalid;

    /// <summary>Renames the item when <paramref name="expectedVersion"/> is the version it holds.</summary>
    public Result<Item> Rename(string name, int expectedVersion)
    {
        if (expectedVersion != Version)
        {
            return ItemErrors.Stale;
        }

        if (!IsValidName(name))
        {
            return ItemErrors.NameInvalid;
        }

        Name = name.Trim();
        Version++;
        return this;
    }

    public ItemDto ToDto() => new(Id, Name, CreatedAt, Version);

    private static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength;
}
