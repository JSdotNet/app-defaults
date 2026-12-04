namespace JSdotNet.AppDefaults.C4.Code;

/// <summary>The part a marked type plays in its aggregate.</summary>
internal enum Role { AggregateRoot, Entity, ValueObject, DomainEvent }

/// <summary>
/// The four domain abstractions that mark a type, in role order. A type is marked by an
/// interface of the name, or a base class of the name or of the name without its leading
/// <c>I</c> (<c>IEntity</c> or <c>Entity</c>).
/// </summary>
internal sealed record Markers(string AggregateRoot, string Entity, string ValueObject, string DomainEvent)
{
    public static readonly Markers Default = new("IAggregateRoot", "IEntity", "IValueObject", "IDomainEvent");

    /// <summary>Four comma-separated names in role order, or the defaults when null.</summary>
    public static Markers Parse(string? value)
    {
        if (value is null) return Default;
        var names = value.Split(',', StringSplitOptions.TrimEntries);
        if (names.Length != 4 || names.Any(n => n.Length == 0))
            throw new ArgumentException("--markers takes four names: aggregate root, entity, value object, domain event");
        return new Markers(names[0], names[1], names[2], names[3]);
    }

    public IEnumerable<(Role Role, string Name)> InPriority()
    {
        yield return (Role.AggregateRoot, AggregateRoot);
        yield return (Role.Entity, Entity);
        yield return (Role.ValueObject, ValueObject);
        yield return (Role.DomainEvent, DomainEvent);
    }

    /// <summary>The names a base class may carry for a marker: the name itself, and IEntity as Entity.</summary>
    public static IEnumerable<string> BaseNames(string marker)
    {
        yield return marker;
        if (marker.Length > 1 && marker[0] == 'I' && char.IsUpper(marker[1])) yield return marker[1..];
    }

    /// <summary>Whether <paramref name="name"/> is a marker itself, or a marker's base class.</summary>
    public bool IsMarkerName(string name) => InPriority().Any(m => BaseNames(m.Name).Contains(name, StringComparer.Ordinal));

    public static string Label(Role role) => role switch
    {
        Role.AggregateRoot => "aggregate root",
        Role.Entity => "entity",
        Role.ValueObject => "value object",
        Role.DomainEvent => "domain event",
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };
}

/// <summary>What the run found worth a person's attention, sorted; never changes the exit code.</summary>
internal sealed class CodeReport
{
    private readonly SortedSet<string> _lines = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Lines => _lines;

    public void Add(string kind, string message) => _lines.Add($"{kind}: {message}");
}
