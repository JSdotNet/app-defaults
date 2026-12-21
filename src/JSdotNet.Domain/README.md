# JSdotNet.Domain

Domain building blocks for .NET applications: entity and aggregate bases, and named rules whose
violations come back as a `Result`.

```powershell
dotnet add package JSdotNet.Domain
```

Needs the .NET 11 SDK: `Result` is a C# 15 union, and the analyzers load only into that SDK's
compiler or a newer one.

- `JSdotNet.Domain.Entities` — three markers with no member, `IEntity`, `IAggregateRoot` and
  `IDomainEvent`, and the types that carry state:
  - `IEntity<TId>`, an `IEntity` with its `Id`, and `Entity<TId>`, equal by type and id.
  - `IVersionedAggregateRoot`, an `IAggregateRoot` with a `Version` concurrency token and the
    domain events its behaviour raised, which `DequeueEvents()` hands to the saving caller.
  - `AggregateRoot<TId>` and its immutable counterpart `ImmutableAggregateRoot<TSelf, TId>`
    (below), which both implement it. An aggregate that needs neither a version nor events
    carries `IAggregateRoot` alone.
- `JSdotNet.Domain.Rules` — named rules. `Rule.Guard<T>(id, predicate, message)` rejects a
  change: `Enforce` returns a `Result` whose `Failure` carries an `Error` coded by the rule id, `Check` answers the same
  question for callers that only read. `Rule.Effect(id)` makes a change happen through a
  `static` lambda, so the hot path allocates no closure: `Apply(state, argument, change)` changes
  an object in place, and `Apply(value, argument, change)` with a lambda that returns the new
  value replaces a value, such as a record updated with `with`, and returns it. A rule id is
  `<context>.<aggregate>.<rule>` in kebab case, as `work.task.status-lifecycle`.

```csharp
public static readonly Guard<(EntryStatus From, EntryStatus To)> StatusLifecycle =
    Rule.Guard<(EntryStatus From, EntryStatus To)>(
        "work.task.status-lifecycle",
        t => EntryStatusFlow.Allows(t.From, t.To),
        t => $"{t.From} cannot move to {t.To}");

public Result ChangeStatus(EntryStatus target)
{
    if (StatusLifecycle.Enforce((Status, target)) is Failure refused)
        return refused;

    Status = target;
    return Result.Success();
}
```

The outcome types come from [`JSdotNet.Results`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Results/README.md), which this package brings along.
[`JSdotNet.Domain.Testing`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/README.md) proves each rule in the test run, and
[`JSdotNet.Validation`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation/README.md) and [`JSdotNet.Validation.Blazor`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation.Blazor/README.md) surface a rule on a form.

## Analyzers

Shipped in the package and on as soon as it is taken, together with the `JSRES` analyzers of
`JSdotNet.Results`:

| Id | Severity | Reports |
| --- | --- | --- |
| `JSDOM001` | error | A constant rule id passed to `Rule.Guard` or `Rule.Effect` that is not `<context>.<aggregate>.<rule>` in kebab case, and every rule whose id another rule in the compilation also uses |
| `JSDOM002` | warning | A public instance method of an `Entity<TId>`, `AggregateRoot<TId>` or `ImmutableAggregateRoot<TSelf, TId>` subtype that changes its state — assigns a member, raises a domain event, adds to or removes from a collection it holds, or builds a new version with `with` — and returns `void` instead of `Result` or `Result<T>`; an immutable aggregate's `Result<TSelf>` is the transition it expects. In any member of an immutable aggregate, whatever it returns, a new version — a `with` on the instance or a `Raise` — left as a statement or assigned to `_` |
| `JSDOM003` | warning | A `throw` in an `Entity<TId>`, `AggregateRoot<TId>` or `ImmutableAggregateRoot<TSelf, TId>` subtype, or a type nested in one, of anything but `ArgumentException` and its subtypes; a rethrow and a throw helper such as `ArgumentNullException.ThrowIfNull` are not reported |
| `JSDOM004` | error | A `set` accessor, of any accessibility, on an `ImmutableAggregateRoot<TSelf, TId>` subtype or a record nested in one |
| `JSDOM005` | error | A `public` or `protected` `init` accessor on such a type, `internal` combinations included, so neither outside code nor a subtype can `with` it; a nested record's positional parameters are its construction and are not reported |
| `JSDOM006` | error | A field on such a type that is not `readonly` |
| `JSDOM007` | error | An instance field or auto-property on such a type typed as a mutable collection: an array, or any type implementing `ICollection<T>` or `ICollection` outside `System.Collections.Immutable` and `System.Collections.Frozen` (their nested builders included), as `List<T>`, `Dictionary<TKey, TValue>` or `HashSet<T>` |
| `JSDOM008` | error | An `ImmutableAggregateRoot<TSelf, TId>` subtype with an instance field of its own — a property's backing field and a positional parameter included, its `Id` override's not — that does not declare both `Equals` over its own type and `GetHashCode()`, so C# compares it field by field |
| `JSDOM009` | error | A persistence attribute on an `ImmutableAggregateRoot<TSelf, TId>` subtype, a property or field of one (`[field: …]` and a positional parameter's `[property: …]` included), or a record nested in one: any attribute whose class or a base of it lives in `System.ComponentModel.DataAnnotations.Schema` or a `Microsoft.EntityFrameworkCore` namespace, and `[Key]`, `[Timestamp]` and `[ConcurrencyCheck]`; validation annotations such as `[Required]` are not reported |

Raise the warnings for code that has moved to the rules with
`dotnet_diagnostic.JSDOM002.severity = error` in its `.editorconfig`. A build that lists them in
`WarningsNotAsErrors` keeps them warnings whatever `.editorconfig` says; clear that list for the
project instead.

## Rule catalog

The `JSdotNet.Domain` package carries a source generator that writes a `RuleCatalog` into every
assembly declaring a rule as a static field or property: each rule's id, declaring type and
member. A rule it cannot list (an id that is not a constant, a generic declaring type, an
instance member) or an id declared twice is a warning, `JSDOMGEN001` to `JSDOMGEN003`.

The analyzers and the generator need no reference of their own. They run in every project the
package reaches, also when it arrives through another project or package.

## Immutable aggregates and value objects

An immutable aggregate is a `sealed record` deriving from `ImmutableAggregateRoot<TSelf, TId>`
with itself as `TSelf`. Its behaviour never changes it: each transition returns a new version,
built with `with`, and the caller keeps that one.

```csharp
public sealed record Booking : ImmutableAggregateRoot<Booking, BookingId>
{
    private Booking(BookingId id, int nights) => (Id, Nights) = (id, nights);

    public override BookingId Id { get; }
    public int Nights { get; private init; }

    public static Result<Booking> Book(BookingId id, int nights) => new Booking(id, nights);

    public Result<Booking> Extend(int nights) =>
        (this with { Nights = Nights + nights }).Raise(new BookingExtended(Id, nights));

    public bool Equals(Booking? other) => base.Equals(other);
    public override int GetHashCode() => base.GetHashCode();
}
```

- `Id` is abstract; the subtype declares it get-only and sets it in its constructor, so no `with`
  can change the identity.
- `Version` is the concurrency token persistence sets (`protected init`); behaviour never moves it.
- `PendingEvents` is an `ImmutableArray<IDomainEvent>`. `Raise(event)` returns a copy with the event
  appended and leaves the receiver as it was; `DequeueEvents()` returns the pending events and a
  copy with none. `IVersionedAggregateRoot.DomainEvents` is `PendingEvents`.
- Equality is the type and `Id` alone, so two versions of one aggregate are the same aggregate. A
  screen deciding whether to refresh compares `Version`. C# writes a field-by-field equality into
  every record, so a subtype with state of its own declares the two members above to keep it on
  the identity.
- `JSDOM004`–`JSDOM007` hold it to that, as errors: no `set`, no `public` or `protected` `init`, only
  `readonly` fields and no mutable collection, on the aggregate and on every record nested in it.
  `JSDOM008`, an error too, reports a subtype with state of its own that leaves the equality pair
  out. `JSDOM009`, an error, reports a persistence attribute on it, a member or a nested record:
  the repository maps it in `Storage/`. A mutable `AggregateRoot<TId>` or `Entity<TId>` subtype is
  not reported.
- `JSDOM002` reports a new version built and thrown away, and `JSDOM003` a throw of anything but an
  argument guard, as on the mutable base.

A value object has no marker type: it is a `record` with a `static Result<T> Create(...)` factory
that refuses an invalid value. `with` on a value object skips `Create`, so only the type's own
members use it.

```csharp
public sealed record Nights
{
    private Nights(int value) => Value = value;
    public int Value { get; private init; }

    public static Result<Nights> Create(int value) =>
        value >= 1 ? new Nights(value) : Error.Validation("sample.booking.nights", "A stay is a night or more.");
}
```
