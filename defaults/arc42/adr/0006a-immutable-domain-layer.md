---
title: "ADR 0006a: Immutable Domain Layer"
date: 2026-12-24
status: Proposed
tags: [ddd, domain-model, aggregates, immutability, records, always-valid, immutable-collections, decider, time-provider, concurrency, adr]
---
# ADR 0006a: Immutable Domain Layer

**A trial for new apps: the domain layer becomes immutable.** Against the standing choice of
[ADR 0006](0006-domain-layer.md), a behaviour returns a new aggregate instead of changing the one it is
called on. A new app opts in by naming this record in its own decision record; every other app keeps
ADR 0006.

## Why

- A mutable aggregate grows dozens of mutators. Each is a chance to leave the object half-changed or to
  forget an event.
- A mutable aggregate has no before state to diff, undo or audit, and a shared instance is unsafe across
  threads.
- Everything around the domain is already immutable: commands, queries, responses, events and value
  objects are records.
- Retrofitting immutability onto a mature model costs a rewrite; starting with it costs little.

## Rejected

| Alternative | Why it lost |
|---|---|
| Immutable responses and commands only, mutable domain | The cheap partial step for an existing app; for a new app it leaves the core problems in the domain |
| Full decider and event sourcing everywhere | Strongest guarantees, but forces an event store and projections on modules that need neither; offered per module under rule 7 |

## Consequences

**What it brings**

- **Thread safety.** A state can be shared, cached or read in parallel without locks.
- **Before and after are both in hand**, so diff, undo, audit and "what changed" come free.
- **No half-applied mutation.** A rule that fails returns before anything new exists.
- **Pure tests**: inputs in, state and events out, nothing to arrange beyond values.
- **A path to event sourcing.** Events already travel with each state change; a module can
  move to a decider without changing its handlers' shape.
- Time, ids and randomness are explicit, so behaviour is deterministic.

**What it costs**

- **A discarded result is a silent bug** until the analyzer is in place; the analyzer is part
  of adopting this ADR, not an extra.
- **Verbosity on wide aggregates.** Each behaviour checks, copies and re-checks; an
  aggregate with dozens of behaviours shows it. Splitting the aggregate is often the real fix.
- **Persistence and rehydration need design**: explicit mapping or constructor binding,
  detaching tracked instances, and setting the original concurrency token by hand.
- **The `with` discipline** is a convention the compiler only half-enforces: `private init`
  blocks outside `with`, but inside the type a missed `Checked` call skips the invariants.
- Allocation per behaviour; negligible for business code, visible in a hot loop.

## How to apply

When accepted, it replaces these parts of [chapter 08](../08-crosscutting-concepts.md#domain-model): the
`private set` and `IReadOnlyList<T>` rules, the `List<T>` fields behind them, and the mutable
`AggregateRoot<TId>` base. The "rich entities" approach of [ADR 0006](0006-domain-layer.md#how-to-apply) and the
[data provider](0005-persistence.md#data-provider) repository, which stages a tracked instance, change
with it.

An aggregate is a value in time: a behaviour takes
the current state and its inputs and returns the next state, carrying the events it caused.
It composes with ADR 0007 unchanged: every behaviour returns a `Result<T>`, and its `Ok` case
carries the new instance. Only the use case moves from one state to the next.

### Rules

1. **No setters and no mutable fields.** State is fixed at construction. Properties are
   get-only or `private init`; there are no `set` accessors and no non-`readonly` fields.
2. **A behaviour returns a new instance**, never `void`: `Result<Order> Submit(DateTimeOffset
   now)` returns a `Failure` when a rule refuses and `Ok<Order>` with the new order on
   success. The receiver is unchanged after the call. A behaviour that would return a child
   (`AddLine`) returns `Result<Order>` too, because the child alone loses the new root; the
   caller reads the child from the new root.
3. **Every path to an instance validates (always-valid).** A public factory returns a `Result`
   for expected input errors; a private constructor guards the invariants. A behaviour checks
   its rules **before** it copies, so a failure never builds an invalid instance. `with` copies
   the object **without running a constructor or factory**, so it skips those checks: `with` is
   used only inside the type, every settable property is `private init` (so outside code
   cannot `with` it), and every behaviour re-checks the invariants on its copy. Value objects
   already fit — a record with a `Result<T> Create` factory (chapter 08) — and the same
   warning holds for them: `with` on a value object bypasses `Create`.
4. **Collections are immutable**: `ImmutableArray<T>` (small, read-mostly) or `ImmutableList<T>`
   (often appended), never a `List<T>` behind `IReadOnlyList<T>`. A record compares a collection
   member by reference, so a value object that holds a collection overrides `Equals` and
   `GetHashCode` to compare its elements (`SequenceEqual`).
5. **Identity stays, the version moves.** An aggregate's equality is by `Id`, overridden on the
   record, so two versions of one order are the same order. Its `Version` is the
   optimistic-concurrency token (ADR 0005): the version a state was loaded with is the expected
   version when the next state is saved.
6. **No ambient input.** The clock, new ids and randomness are arguments: the handler passes a
   `now` from `TimeProvider`, as ADR 0007 already requires, and an id it created. Domain code
   never reads `DateTime.UtcNow`, `DateTimeOffset.UtcNow`, `Guid.NewGuid()` or `Random.Shared`.
7. **Domain events travel with the new state.** A behaviour adds its events to an immutable
   `ImmutableArray<IDomainEvent> PendingEvents` on the instance it returns. The repository hands
   the new state to the unit of work, whose save has its events handled inside the command's
   transaction (ADR 0008), and a loaded instance has none. There
   is no mutable event list. An event-sourced module returns events
   apart from state — `Ok<Decision<Order>>(newState, events)`, or the **decider**:
   `Decide(command, state) -> events` and `Evolve(state, event) -> state`, with state only
   ever built by folding events.
8. **Only the use case swaps the reference.** The handler loads the state, calls one pure
   domain behaviour, and saves the new state with the version it loaded as the expected
   version. It never chains behaviours on a discarded result, and nothing below it holds or
   replaces "the current order".

**The package.** [`JSdotNet.Domain`](../building-blocks/domain-rules.md) ships this shape as
`ImmutableAggregateRoot<TSelf, TId>`: `Version`, `PendingEvents`, a `Raise` that returns the next
version, and equality by `Id`, with analyzers `JSDOM002` and `JSDOM004`–`JSDOM008` holding a
subtype to rules 1, 2, 4 and 5, and `JSDOM009` keeping persistence attributes off it, so the
repository's mapping choice below stays in `Storage/`. An app on the package derives from it
and returns the `Result` of
[`JSdotNet.Results`](../building-blocks/results.md). The example below writes the root out by hand,
without the base, and returns that `Result`: `Ok<T>` or a `Failure` carrying an `Error` with a
`<context>.<aggregate>.<rule>` code. A behaviour's refusals come from the named rules of
[chapter 08](../08-crosscutting-concepts.md#rules-and-results). The unit of work tracks an
`IVersionedAggregateRoot`, which the package's base implements.

### Example

The aggregate: a private constructor, a factory, behaviours that return the new state with its
pending events, and equality by `Id`. `AddLine` takes its input as a
[spec](0004-solution-structure.md#spec-interfaces).

```csharp
namespace Company.Product.Orders.Domain;

public sealed record Order : IAggregateRoot
{
    private Order(Guid id, Guid customerId, Address shippingAddress,
                  OrderStatus status, ImmutableArray<OrderLine> lines, uint version)
    {
        (Id, CustomerId, ShippingAddress, Status, Lines, Version) =
            (id, customerId, shippingAddress, status, lines, version);
        EnsureInvariants();
    }

    public Guid Id { get; }
    public Guid CustomerId { get; }
    public Address ShippingAddress { get; }
    public OrderStatus Status { get; private init; }
    public ImmutableArray<OrderLine> Lines { get; private init; }
    public uint Version { get; }
    public ImmutableArray<IDomainEvent> PendingEvents { get; private init; } = [];
    public decimal Total => Lines.Sum(l => l.LineTotal);

    public static Result<Order> Create(Guid id, Guid customerId, Address shippingAddress) =>
        id == Guid.Empty || customerId == Guid.Empty
            ? Error.Validation("orders.order.has-ids", "An order and its customer need ids.")
            : new Order(id, customerId, shippingAddress, OrderStatus.Draft, [], version: 0);

    // Storage rehydrates through the same constructor, so stored state is checked too.
    public static Order Restore(Guid id, Guid customerId, Address shippingAddress,
                                OrderStatus status, ImmutableArray<OrderLine> lines, uint version) =>
        new(id, customerId, shippingAddress, status, lines, version);

    // Returns the new root, not the line; the caller reads the line from it.
    public Result<Order> AddLine(IAddOrderLineSpec spec)
    {
        if (OrderRules.OnlyADraftChanges.Enforce(Status) is Failure notADraft)
            return notADraft;
        if (OrderRules.QuantityIsPositive.Enforce(spec.Quantity) is Failure notPositive)
            return notPositive;

        return Checked(this with
        {
            Lines = Lines.Add(new OrderLine(spec.ProductId, spec.Quantity, spec.UnitPrice)),
        });
    }

    public Result<Order> Submit(DateTimeOffset now)
    {
        if (OrderRules.OnlyADraftChanges.Enforce(Status) is Failure notADraft)
            return notADraft;
        if (OrderRules.SubmittedWithLines.Enforce(Lines.Length) is Failure empty)
            return empty;

        return Checked(this with
        {
            Status = OrderStatus.Submitted,
            PendingEvents = PendingEvents.Add(new OrderSubmitted(Id, CustomerId, Total, now)),
        });
    }

    // Identity, not value: every version of this order is the same order.
    public bool Equals(Order? other) => other is not null && Id == other.Id;
    public override int GetHashCode() => Id.GetHashCode();

    // `with` skipped the constructor; run its checks on the copy.
    private static Order Checked(Order copy) { copy.EnsureInvariants(); return copy; }

    private void EnsureInvariants()
    {
        if (Status == OrderStatus.Submitted && Lines.IsEmpty)
            throw new InvalidOperationException("A submitted order has at least one line.");
    }
}
```

The use case is the only place the reference moves: load, call the pure domain, stage the new state
with the expected version, save the unit of work, and pass every other outcome through. Its endpoint is left out here.

```csharp
namespace Company.Product.Orders.Commands;

public static class SubmitOrder
{
    public sealed record Command(Guid OrderId, uint Version);

    public sealed record Response(Guid Id, decimal Total);

    internal sealed class Handler(IOrderRepository orders, IOrdersUnitOfWork unitOfWork, TimeProvider time)
        : ICommandHandler<Command, Response>
    {
        public async Task<Result<Response>> Handle(Command command, CancellationToken ct)
        {
            if (await orders.GetByIdAsync(command.OrderId, ct) is not { } loaded)
                return Error.NotFound("orders.order.not-found", "The order does not exist.");
            if (loaded.Version != command.Version) // the client read a stale order
                return Error.Conflict("orders.order.stale", "The order changed since it was read.");

            return loaded.Submit(time.GetUtcNow()) switch
            {
                Ok<Order>(var next) => await SaveAsync(next, expectedVersion: loaded.Version, ct),
                Failure refused => refused,
            };
        }

        private async Task<Result<Response>> SaveAsync(Order next, uint expectedVersion, CancellationToken ct)
        {
            orders.Replace(next, expectedVersion);
            return await unitOfWork.SaveChangesAsync(ct) switch
            {
                Ok => new Response(next.Id, next.Total),
                Failure { Error.Type: ErrorType.Conflict } => // another write moved the version on
                    Error.Conflict("orders.order.stale", "The order changed since it was read."),
                Failure failed => failed,
            };
        }
    }
}

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct);

    // Stages next in place of the loaded state: its root always as modified, with expectedVersion as the
    // original concurrency token. Hands it to the unit of work, whose save takes next.PendingEvents.
    void Replace(Order next, uint expectedVersion);
}
```

### Fit with the layering

| Layer (ADR 0004) | Holds | Changes from the mutable default |
|---|---|---|
| The packages `JSdotNet.Domain` and `JSdotNet.Results` | Base types, markers, `Result<T>` | `ImmutableAggregateRoot<TSelf, TId>` instead of `AggregateRoot<TId>` |
| Module `Domain/` | Pure records: aggregates, entities, value objects, events | No setters, immutable collections and `PendingEvents`, no clock |
| The use case's `Handler` (ADR 0007) | Load, call one behaviour, stage with expected version, save | Holds both states; passes `now` and new ids |
| Module `Storage/` (ADR 0005) | Mapping, the concurrency check, the unit of work, the read-only context | Stages a new instance, not one EF Core tracks; the unit of work takes the events of the last version staged, whose `PendingEvents` holds the earlier ones too |
| Endpoints, frontend | Unchanged | Still commands, queries and responses only |

**Persistence.** EF Core tracks instances, and an immutable aggregate is replaced rather than
changed, so the repository decides per aggregate:

- **Explicit mapping (default).** `Storage/` loads a persistence row with
  `AsNoTracking`, rehydrates through `Restore`, and on save maps `next` onto a row whose
  original `Version` is `expectedVersion`, so EF Core's concurrency check compares the right
  token. The domain stays free of EF Core shapes.
- **Constructor binding.** When the record's shape maps one to one, EF Core binds the
  constructor and owned or complex types directly; the repository detaches the loaded
  instance, calls `Update(next)` and sets the `Version` property's original value to
  `expectedVersion`. `PendingEvents` is ignored in the mapping.

`Replace` always marks the root row `Modified`, also when only a child changed. Otherwise the save never
checks the root's version, and of two writers that change only a line the last one wins unseen. The unit
of work cannot do this for an explicitly mapped aggregate, because its `DbContext` does not know the type:

```csharp
// Storage/OrderRepository.cs, explicit mapping
if (db.Orders.Local.FindEntry(next.Id) is { State: EntityState.Unchanged } saved)
    saved.State = EntityState.Detached; // written by an earlier save in this transaction

var root = db.Entry(OrderRow.From(next));
root.State = EntityState.Modified; // the root's own columns only
root.Property(r => r.Version).OriginalValue = expectedVersion;
root.Property(r => r.Version).CurrentValue = expectedVersion + 1; // only without a row version (ADR 0005)
```

- **Stage each line and each owned value object too**, by what changed; the root's state does not cover
  them, and the save skips them silently. A row an earlier save wrote is detached first, like the root's.
- **Without a row version**, the repository sets the new `Version` of an explicitly mapped root, as above.
  With constructor binding the unit of work increments it, as for a mutable aggregate.
- **An aggregate is staged once per save.** A second `Replace`, or a `Replace` after `Add`, throws: a load
  does not see what is staged, so the second state would drop the first. Reactions that change one
  aggregate share one `Replace`.
- **A new aggregate goes through `Add`**, which stages its rows as `Added` and calls `Track`; it has no
  version to check.
- **An integration test** changes only a child from two stale copies and expects the second save to be a
  `Conflict`.

Either way the repository stages `next` on the unit of work's `DbContext` and calls `Track(next)`; the
handler's `SaveChangesAsync` writes it.
Queries rehydrate nothing: they project from `IReadOnly<T>`, as with a mutable model.

**A discarded result is a silent bug**: `order.Submit(now);` compiles and changes nothing. The
exhaustive `switch` (CS8509 as an error, ADR 0001) catches an unhandled outcome but not a
discarded one, so the app enables an analyzer as an error: `CA1806` with the
domain behaviours listed in `dotnet_code_quality.CA1806.additional_use_results_methods`, or a
small Roslyn rule that flags any discarded `Result<T>` from an `IAggregateRoot`. JetBrains'
`[MustUseReturnValue]` adds the IDE hint.

**Tests** stay pure (ADR 0014): call the behaviour, assert on the returned state and its
`PendingEvents`, and assert the original instance is unchanged. No doubles, no fake clock —
`now` is an argument.

### Further reading

- [Functional Event Sourcing Decider](https://thinkbeforecoding.com/post/2021/12/17/functional-event-sourcing-decider) — Jérémie Chassaing
- [Domain Modeling Made Functional](https://pragprog.com/titles/swdddf/domain-modeling-made-functional/) — Scott Wlaschin
- [Records](https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record) and the [`with` expression](https://learn.microsoft.com/dotnet/csharp/language-reference/operators/with-expression)
- [System.Collections.Immutable](https://learn.microsoft.com/dotnet/api/system.collections.immutable)
- [TimeProvider](https://learn.microsoft.com/dotnet/standard/datetime/timeprovider-overview)
- [EF Core entity types with constructors](https://learn.microsoft.com/ef/core/modeling/constructors) and [concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)
- [CA1806: Do not ignore method results](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1806)
