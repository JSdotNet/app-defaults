---
title: "08 Crosscutting Concepts"
date: 2026-12-20
status: Accepted
tags: [arc42, crosscutting-concepts, handler-pipeline, caching, feature-flags, idempotency, api-versioning, logging, audit, background-jobs, testing, code-style, domain, time, concurrency, real-time, secrets, validation, ddd, domain-model, aggregates, value-objects, domain-events, invariants, rules, proof-fact, rule-knockout, blazor-forms, markers, c4, notifications, push, retries, outbox, file-storage, blob-storage, azure, ports-and-adapters, aspire]
---
# 08 Crosscutting Concepts

The rules every module follows for concerns that cut across the
[building-block view](05-building-block-view.md). One answer per concern; each section links the
ADR that decides it. A project's own `08-crosscutting-concepts.md` links this page and adds
only concepts of its own.

## Caching

Decided by [ADR 0005](adr/0005-persistence-and-messaging.md) (the source of truth) and
[ADR 0004](adr/0004-observability-and-resilience.md) (the metrics).

- Cache only for a named read-performance or cost goal. **Cache-aside** is the pattern.
- The cache lives in an adapter or a dedicated read service, never in a handler or an entity.
- Cache read models, reference data, expensive external lookups and computed views. Never
  cache write-side aggregate state, an authorization decision, or data whose invalidation has
  no owner.
- Keys are explicit and versioned; every entry has a bounded TTL.
- Define invalidation before adding the entry: evict on the integration event when the module
  already emits one, otherwise a short TTL plus eviction on known writes.
- Record hit and miss metrics. Cache content is disposable; the backing store stays the truth.

## Feature flags

Decided by [ADR 0002](adr/0002-aspire-configuration-and-infrastructure.md) (flags are
validated options) and [ADR 0004](adr/0004-observability-and-resilience.md) (a risky rollout
is watched).

- A flag hides incomplete or high-risk work that has to merge before it is released; it is not
  a configuration switch.
- Every flag has an owner and a removal point, and is deleted once the feature is released.
- Prefer one coarse release flag per feature over scattered low-level toggles; never nest them.
- A flag never bypasses a security or data-integrity rule.
- A flagged rollout is paired with telemetry and a rollback path ([pipeline](building-blocks/pipeline.md#rollback)).

## Idempotency

Decided by [ADR 0005](adr/0005-persistence-and-messaging.md) (at-least-once delivery
to durable handlers and event consumers) and [ADR 0007](adr/0007-http-api.md) (the command endpoints).

- A command endpoint with an expensive or externally visible side effect is idempotent:
  payments, registrations and invitations, webhook-triggered commands, and any endpoint a
  browser or mobile client retries.
- Use an explicit idempotency key or a naturally unique business key, and store enough of the
  outcome to return the same result for a duplicate.
- Duplicate detection survives a restart, and sits at the application boundary, never only in
  the UI.
- Every `[Durable]` event handler, message consumer and background job is idempotent.
- No retry is added to a command that is not idempotent yet.

## API versioning

Decided by [ADR 0007](adr/0007-http-api.md).

- Evolve the contract additively within one version: new fields are optional, request and
  response types are explicit.
- Remove or rename a field only through a documented deprecation; deprecate before removing.
- A new version only when a change cannot stay compatible (behaviour or meaning changes); the
  old version stays supported for a documented transition period.
- The Problem Details shape is the same in every version. A solution uses one versioning
  scheme throughout.
- Generated clients ([ADR 0007](adr/0007-http-api.md)) are regenerated in the change that
  alters the OpenAPI document.

## Logging and audit

Decided by [ADR 0004](adr/0004-observability-and-resilience.md) (diagnostic logs) and
[ADR 0008](adr/0008-security.md) (audit records).

- **Diagnostic logs** are structured `[LoggerMessage]` source-generated methods, never string
  interpolation. They carry the module and feature, the trace id, the failure reason with its
  dependency, and the state changes support needs. The
  [handler pipeline](building-blocks/handler-pipeline.md#tracing) opens the scope with the module and
  use case, and logs the rule id of a failure.
- **Audit records** are not log events. Every write and every denied attempt writes one with
  who (user, and agent when one acts for the user), what, which resource, the outcome, when,
  and the trace id. They are stored and queried apart from diagnostic logs.
- Secrets, tokens and sensitive personal data are redacted from both.

## Background jobs

Decided by [ADR 0005](adr/0005-persistence-and-messaging.md) (the optional outbox),
[ADR 0004](adr/0004-observability-and-resilience.md) (telemetry, resilience) and
[ADR 0008](adr/0008-security.md) (worker identity).

- Long-lived work is a `BackgroundService` hosted in the module's Api; scheduling and
  transport stay in that host or its adapter. A job orchestrates and holds no domain rule.
- A job changes state by calling a command handler, from one DI scope per item, so it goes through the
  same [pipeline](building-blocks/handler-pipeline.md#callers) as an endpoint.
- Work that must survive a restart is a row written with the change that caused it, or a message in a
  durable queue, never an in-memory list. A reaction to a domain event gets its row by marking the
  handler `[Durable]`.
- Every job is idempotent and honours its `CancellationToken` end to end; a loop always has a
  delay or backoff.
- Retries live at the job runner or the adapter; repeated failures go to a dead-letter or
  another operator-visible path. Payloads are small and explicit.
- Each job emits logs, traces and metrics, and runs under its own narrowly scoped identity.

## Validation

Decided by [ADR 0006](adr/0006-application-layer.md).

- **In the pipeline**, every `[ValidatableType]` command and query is checked before its handler
  runs, for every caller ([handler pipeline](building-blocks/handler-pipeline.md#validation)). Its
  attributes cover transport shape (required fields, format, simple ranges) and, through
  `[Rule<T>]`, each domain rule that needs only the command. Over HTTP a failure is a 400 Problem
  Details with an `errors` extension (ADR 0007).
- **In the domain**, factories and behaviour methods enforce invariants and state transitions
  and return `Result` ([domain model](#domain-model)). Validating the command never stands in for
  them, and a rule that needs the current state exists only there.

### Blazor forms

A form validates through the same `Microsoft.Extensions.Validation` as a command, so it adds no
validation library.

- The form model carries `[ValidatableType]`, and each assembly that holds such models makes
  **one `AddValidation()` call** of its own. A source generator builds the metadata per assembly,
  and a model without metadata is skipped in silence.
- A domain guard a form can break is surfaced with `[Rule<T>]` from
  [`JSdotNet.Validation`](../../src/JSdotNet.Validation/README.md), where `T` is an adapter that
  maps the form onto **the same `Guard`** the aggregate enforces. The rule's logic is never
  written twice.
- A violation reaches the form as a message on its field. An error the save returns goes to the
  field whose `[Rule<T>]` carries its code, with `messages.Add(editContext, failure.Error)` on
  the form's `ValidationMessageStore`, from
  [`JSdotNet.Validation.Blazor`](../../src/JSdotNet.Validation.Blazor/README.md).
- The form's check is a courtesy to the person typing: the aggregate enforces its rule again on
  every save.

```csharp
[ValidatableType]
public sealed class AddLineForm
{
    [Required]
    [Rule<QuantityIsPositiveOnForm>]
    public int? Quantity { get; set; }
}

public sealed class QuantityIsPositiveOnForm : RuleAdapter<AddLineForm, int>
{
    protected override Guard<int> Guard => OrderRules.QuantityIsPositive;

    protected override bool TryMap(AddLineForm form, out int quantity)
    {
        quantity = form.Quantity.GetValueOrDefault();
        return form.Quantity is not null; // an empty field is [Required]'s to refuse
    }
}
```

## Testing

Decided by [ADR 0010](adr/0010-testing.md); the harness services are a
[building block](adr/0010-testing.md#test-harness).

| Type | Proves | Runs against |
|---|---|---|
| Unit | One behaviour in isolation | Concrete domain objects; NSubstitute only for ports |
| Component (with a UI) | What one Blazor component shows per state and the events it raises | bUnit, in memory, without a browser |
| App seam | A requirement scenario, one test each | A use case through its handler, without the pipeline, in the module's unit test project, ports faked |
| Architecture | Module and folder boundaries (ADR 0003) | Compiled assemblies |
| Integration | One module's Api, adapters and persistence | `WebApplicationFactory` with real dependencies in throwaway containers, `Fake*` adapters for services the app does not own |
| E2E (with a UI) | The critical business journeys | The app started by Aspire, driven by `Microsoft.Playwright` from xUnit (ADR 0010) |

- **Layout.** All under the root `tests/`: `Company.Product.{Module}.UnitTests`,
  `Company.Product.App.Components.UnitTests` when there is a UI,
  `Company.Product.ArchitectureTests`, `Company.Product.IntegrationTests` and
  `Company.Product.E2ETests`. A module gets its own integration or architecture project only
  when its policy differs, and says why.
- **Stack.** xUnit v3 on Microsoft Testing Platform, NSubstitute with its analyzers, Bogus,
  `FakeTimeProvider`, and bUnit when there is a UI. Another test library needs an ADR first.
- **Shape.** Every test marks `// Arrange`, `// Act`, `// Assert`, with one act. Names state
  behaviour: `Should_ExpectedBehavior_When_State` for unit tests,
  the scenario's own title for app seam tests,
  `Scenario_ShouldOutcome_WhenCondition` for integration tests, and
  `ModuleOrLayer_Should_EnforcePolicy` for architecture tests.
- **Data.** Builders and factories create test objects; a test never news up an aggregate a
  builder exists for. Bogus is seeded wherever a test asserts on a generated value.
- **Unit.** Test-first. Each behaviour gets a happy path, a critical failure and an edge case.
  `[Theory]` covers variations. Prefer real domain objects over substitutes.
- **Component.** One Blazor component rendered by bUnit, asserting on its markup and the events it
  raises: one test per state the component can show. They run with the unit tests.
- **Rule proofs.** Every named domain rule has a `[ProofFact("<rule-id>")]` knockout test from
  [`JSdotNet.Domain.Testing`](../../src/JSdotNet.Domain.Testing/README.md), which runs the test
  with the rule on and again with it knocked out. The verdict must be PROVEN in the ordinary test
  run; any other fails it. A `RuleCoverageGate` per domain assembly fails while a rule has no
  proof. Knockout shows that a rule is load-bearing, not that its limit is right, so a boundary
  (`<` against `<=`) gets ordinary tests at the edge values. The
  [proof recipe](../../src/JSdotNet.Domain.Testing/proof-recipe.md) turns the verdicts into evidence.
- **Architecture.** NetArchTest rules written as policy: nothing under `Domain/` uses EF Core,
  ASP.NET Core, `Storage/` or a use case; modules reach each other only through `Contracts` or
  integration events; the shared kernel depends on no module. Every assembly under test has an
  `AssemblyReference` marker type. A rule changes in the same pull request as the ADR that
  changes the policy. Beside them, one test per module resolves every handler inside the
  [pipeline](building-blocks/handler-pipeline.md#tests).
- **Integration.** Gray-box: assert on the HTTP response, the persisted state and the emitted
  event, never on private detail. Migrations run for real. Only services outside the app are
  faked.
- **E2E.** Black-box and few: the primary journeys, the critical failures and the security
  journeys. The suite reads the URL Aspire assigned and fails on server-side and
  browser errors. On failure it keeps screenshots, browser and network logs, and trace
  ids.
- **CI.** Cheapest first (unit, architecture, integration, then E2E); every type blocks a
  merge.

## Code style and domain code

Decided by [ADR 0001](adr/0001-platform-and-build.md) (one `.editorconfig`, style enforced in
the build) and [ADR 0006](adr/0006-application-layer.md) (handlers and the domain). The
aggregate shape is in [domain model](#domain-model).

**All C#** follows the
[Microsoft C# coding conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions),
plus:

- File-scoped namespaces, `using` directives outside them, one type per file. A use case is the
  exception: its types nest in one class, in one file ([ADR 0003](adr/0003-solution-structure.md#a-use-case)).
- Classes are `sealed` unless inheritance is designed.
- Guard clauses at the top of public methods (`ArgumentNullException.ThrowIfNull`), with
  `nameof` for parameter names.
- `var` when the type is obvious from the right-hand side.
- `async` all the way; never `.Result` or `.Wait()`.
- Full names, no abbreviations. Comments say why, not what. No commented-out code.

**Domain code** (aggregates, entities, value objects, domain services) also keeps these rules;
handlers follow them where they fit, while commands, responses, configuration and infrastructure are exempt:

- One level of indentation per method, and no `else`: return early instead.
- State changes only through behaviour methods; properties have `private set` or `init`.
- A collection that carries behaviour is a first-class collection type; collections are
  exposed as `IReadOnlyList<T>`.
- A value object wraps a primitive only when it carries a rule or groups fields; a lone `Guid`,
  name or number stays a primitive ([04](04-solution-strategy.md)).
- Small classes: about ten methods and fifty lines. At most two injected collaborators besides
  the logger; more means a missing facade.
- One dot per line in a chain that walks across objects.
- A **specification** (`ISpecification<T>`) is used only for a rule with several conditions, a
  rule shared between aggregates, or a rule that is composed with `And`/`Or`/`Not`. A simple
  invariant is a named [`Guard` rule](#rules-and-results) instead. A specification is named in
  the ubiquitous language, lives in `Domain/` beside the aggregate that uses it, and is tested on
  its own. An `I…Spec` interface is something else: the [input of a
  behaviour](adr/0003-solution-structure.md#spec-interfaces).

## Time

Decided by [ADR 0006](adr/0006-application-layer.md).

- Inject `TimeProvider` wherever code needs the current time; `DateTime.Now` and
  `DateTime.UtcNow` are not used.
- Store and compare instants as `DateTimeOffset` in UTC; convert to a time zone only at the
  edge.
- Delays and timers take the `TimeProvider` too, so tests drive them with `FakeTimeProvider`.

## Concurrency

Decided by [ADR 0005](adr/0005-persistence-and-messaging.md) (the token) and
[ADR 0007](adr/0007-http-api.md) (the 409).

- Every aggregate has a concurrency token, configured in the module's `Storage/`.
- A command is one transaction. A stale write rolls back everything the command and its in-process
  reactions wrote.
- Clients read the version with the resource and send it back with every change.
- A stale write returns 409 Problem Details; the client re-reads and retries or asks the user.
  The server never merges silently or lets the last write win.
- A workflow across modules is eventual through integration events, never a distributed lock.

## Real-time updates

Decided by [ADR 0007](adr/0007-http-api.md) (the client re-reads through the generated API
client) and [ADR 0002](adr/0002-aspire-configuration-and-infrastructure.md) (the transport is
an Aspire resource). The same nudge drives push [notifications](#notifications).

- **The server pushes a nudge; the client re-reads.** A nudge names what changed (kind and id)
  and nothing more. The client fetches the new state through the normal API, so authorization,
  versioning and concurrency apply exactly as on any other read.
- **The push never carries the data.** A lost or duplicate nudge costs one extra read, never a
  wrong screen.
- The nudge is sent after the change commits, from the outbox ([ADR 0005](adr/0005-persistence-and-messaging.md)).
- A client that reconnects re-reads what it shows, because nudges sent while it was away are
  gone.
- The transport (SignalR, Web PubSub, server-sent events) is the app's choice, recorded in its
  own ADR and hosted through the AppHost.

## Secrets at rest

Decided by [ADR 0002](adr/0002-aspire-configuration-and-infrastructure.md) and
[ADR 0008](adr/0008-security.md).

- Managed identity wherever the target supports it, so there is no secret to keep.
- Locally, Aspire parameters and user secrets are the source; deployed, secrets are set per
  environment with `aspire secret set --environment` and land in Key Vault through
  `aspire deploy` ([07](07-deployment-view.md)). Nothing secret is committed.
- A token the app must keep (a refresh token, a third-party credential) is protected with Data
  Protection before it is stored.
- An API token the app issues is stored only as a hash and shown once.
- Secrets never appear in a log, a trace, an audit record or a Problem Details response.

## Domain model

The `Domain/` folder of a [module](adr/0003-solution-structure.md#module): the aggregates, entities and value
objects that hold the module's state and guard its invariants. The approach is in
[04 Solution Strategy](04-solution-strategy.md#pragmatic-domain-driven-design).

A new app may instead trial the immutable domain layer of
[ADR 0015](adr/0015-immutable-domain-layer.md) (Proposed); this section stays the default until
that ADR is Accepted.

### Base types

The building blocks come from [`JSdotNet.Domain`](../../src/JSdotNet.Domain/README.md), which
brings [`JSdotNet.Results`](building-blocks/results.md) along. A reader and the generated C4 code
level (ADR 0014) see a type's role in what it derives from.

| Role | Written as |
|---|---|
| Aggregate root | `AggregateRoot<TId>`: `Id`, the `Version` concurrency token, `DomainEvents` and `Raise` |
| Immutable aggregate root (ADR 0015) | A `sealed record` on `ImmutableAggregateRoot<TSelf, TId>`: `Raise` returns the next version |
| Child entity | `Entity<TId>`: equal by type and id |
| Value object | A plain `record` or `record struct`, with no base and no marker |
| Domain event | A `record` implementing `IDomainEvent`, raised with `Raise` |

### Rules and results

Each invariant is a **named rule**, declared once as a `static readonly` field. Its id is
`<context>.<aggregate>.<rule>` in kebab case, shared by the chapter that states the rule, the
code that enforces it and the test that proves it.

- **`Guard<T>`** rejects a change. `Enforce` returns a `Result` whose error code is the rule id;
  `Check` answers the same question for a caller that only reads.
- **`Effect`** makes a change happen, such as stamping a time. `Apply` takes a `static` lambda.

```csharp
namespace Company.Product.Orders.Domain;

public static class OrderRules
{
    public static readonly Guard<OrderStatus> OnlyADraftChanges = Rule.Guard<OrderStatus>(
        "orders.order.only-a-draft-changes", status => status == OrderStatus.Draft, "A submitted order cannot change.");

    public static readonly Guard<int> QuantityIsPositive = Rule.Guard<int>(
        "orders.order.quantity-is-positive", quantity => quantity > 0, quantity => $"A quantity of {quantity} is not positive.");

    public static readonly Guard<int> SubmittedWithLines = Rule.Guard<int>(
        "orders.order.submitted-with-lines", lines => lines > 0, "An empty order cannot be submitted.");

    public static readonly Guard<(string Street, string City)> AddressHasStreetAndCity =
        Rule.Guard<(string Street, string City)>(
            "orders.order.address-has-street-and-city",
            address => !string.IsNullOrWhiteSpace(address.Street) && !string.IsNullOrWhiteSpace(address.City),
            "Street and city are required.");

    public static readonly Effect SubmitStampsTheTime = Rule.Effect("orders.order.submit-stamps-the-time");
}
```

### An aggregate root

```csharp
namespace Company.Product.Orders.Domain;

public sealed class Order : AggregateRoot<Guid>
{
    private readonly List<OrderLine> _lines = [];

    private Order(Guid id) : base(id) { } // also EF Core's way in

    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public Address ShippingAddress { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines => _lines;
    public decimal Total => _lines.Sum(l => l.LineTotal);

    public static Order Create(Guid customerId, Address shippingAddress) =>
        new(Guid.CreateVersion7()) { CustomerId = customerId, ShippingAddress = shippingAddress };

    public Result<OrderLine> AddLine(IAddOrderLineSpec spec)
    {
        if (OrderRules.OnlyADraftChanges.Enforce(Status) is Failure notADraft)
            return notADraft;
        if (OrderRules.QuantityIsPositive.Enforce(spec.Quantity) is Failure notPositive)
            return notPositive;

        var line = new OrderLine(Guid.CreateVersion7(), spec.ProductId, spec.Quantity, spec.UnitPrice);
        _lines.Add(line);
        return line;
    }

    public Result Submit(DateTimeOffset now)
    {
        if (OrderRules.OnlyADraftChanges.Enforce(Status) is Failure notADraft)
            return notADraft;
        if (OrderRules.SubmittedWithLines.Enforce(_lines.Count) is Failure empty)
            return empty;

        Status = OrderStatus.Submitted;
        OrderRules.SubmitStampsTheTime.Apply(this, now, static (order, at) => order.SubmittedAt = at);
        Raise(new OrderSubmitted(Id, CustomerId, Total, now));
        return Result.Success();
    }
}

public sealed class OrderLine : Entity<Guid>
{
    internal OrderLine(Guid id, Guid productId, int quantity, decimal unitPrice) : base(id) =>
        (ProductId, Quantity, UnitPrice) = (productId, quantity, unitPrice);

    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => UnitPrice * Quantity;
}
```

### Aggregate rules

- Outside code references only the aggregate root; child entities are created through its
  methods and have `internal` or `private` constructors.
- Every state change is a method named for the business intent that enforces its rules and
  returns a `Result` or `Result<T>` ([Results](building-blocks/results.md)). Setters are private;
  collections are `IReadOnlyList<T>`.
- A `Create` factory builds the root when construction needs a rule.
- A behaviour or factory with more than one data input takes one `I…Spec` interface, which the
  command implements ([ADR 0003](adr/0003-solution-structure.md#spec-interfaces)).
- An aggregate references another aggregate by id, never by navigation property.
- Aggregate methods never call a repository, clock or other infrastructure; the handler
  passes in what they need (the time from `TimeProvider`).
- The model carries no EF Core attributes; mapping lives in [`Storage/`](adr/0005-persistence-and-messaging.md#data-provider).
- `Version` is the concurrency token (ADR 0005): persistence sets it, behaviour never moves it.
- Every domain type is named in a `domain/` chapter's `aliases` (ADR 0014).

The package's `JSDOM` analyzers hold the code to this: `JSDOM001` a malformed or repeated rule
id, `JSDOM002` a state change that returns `void`, `JSDOM003` a `throw` where a `Result` belongs,
and `JSDOM004`–`JSDOM008` the shape of an immutable aggregate.

### Value objects

A value object is a `record` or `record struct` with a factory that validates, used only where
several fields belong together or a rule spans them.

```csharp
public sealed record Address(string Street, string City, string PostalCode, string Country)
{
    public static Result<Address> Create(string street, string city, string postalCode, string country) =>
        OrderRules.AddressHasStreetAndCity.Enforce((street, city)) is Failure refused
            ? refused
            : new Address(street.Trim(), city.Trim(), postalCode.Trim(), country.ToUpperInvariant());
}
```

| Concept | Value object? | Why |
|---|---|---|
| Address, money (amount + currency), date range | Yes | Several fields with a rule between them |
| Email, SKU, phone number | When it has format or parsing rules | A rule worth one place |
| Id, first name, age, quantity | No | One primitive; the aggregate's rule checks it |

### Domain events

A domain event records something the business cares about, as a past-tense record the aggregate
raises with `Raise`. The repository hands each aggregate it saves to the unit of work, and the
[handler pipeline](building-blocks/handler-pipeline.md#unit-of-work-and-events) passes its events to
their handlers inside the same transaction, so a reaction commits with the command. Only a handler
marked [`[Durable]`](building-blocks/handler-pipeline.md#durable-event-handlers) runs after the commit,
from an outbox row; a module without one has no outbox
([ADR 0005](adr/0005-persistence-and-messaging.md)).

```csharp
public sealed record OrderSubmitted(Guid OrderId, Guid CustomerId, decimal Total, DateTimeOffset OccurredAt)
    : IDomainEvent;
```

### Specifications

A query rule that recurs (an "active order for this customer") is a named expression on the
module, reused by repositories and tests; a one-off filter stays inline.

```csharp
public static class OrderSpecifications
{
    public static Expression<Func<Order, bool>> ActiveFor(Guid customerId) =>
        o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled;
}
```

### Tests

Domain behaviour is tested on the entity itself, without doubles, in
`Company.Product.{Module}.UnitTests/Domain/` (ADR 0010). Every rule has a `[ProofFact]`
that must be PROVEN ([Testing](#testing)), and a rule with a limit has edge-value tests beside it.

```csharp
[ProofFact("orders.order.submitted-with-lines")]
public void Should_RefuseToSubmit_When_OrderHasNoLines()
{
    // Arrange
    var order = OrderBuilder.Draft();

    // Act
    var result = order.Submit(DateTimeOffset.UnixEpoch);

    // Assert
    Assert.True(result is Failure { Error.Code: "orders.order.submitted-with-lines" });
    Assert.Equal(OrderStatus.Draft, order.Status);
}

// Knockout cannot tell > 0 from >= 0; the edge values can.
[Theory]
[InlineData(0, false)]
[InlineData(1, true)]
public void Should_AcceptOnlyAPositiveQuantity_When_AddingALine(int quantity, bool accepted)
{
    // Arrange
    var order = OrderBuilder.Draft();

    // Act
    var result = order.AddLine(new AddOrderLine.Command(order.Id, Guid.NewGuid(), quantity, UnitPrice: 10m, order.Version));

    // Assert
    Assert.Equal(accepted, result is Ok<OrderLine>);
}

// Fails while a rule the domain assembly declares has no [ProofFact] here.
public sealed class OrdersRulesAreProved() : RuleCoverageGate(typeof(Order).Assembly);
```

The run writes each verdict to `rule-proofs.json`; the
[proof recipe](../../src/JSdotNet.Domain.Testing/proof-recipe.md) reports them per invariant.

### Anti-patterns

| Anti-pattern | Instead |
|---|---|
| Anemic entity with public setters, rules in services | Methods on the entity that check and change state |
| A value object for every primitive | Primitives, checked by the entity |
| A repository for a child entity | Load the root and go through it |
| Handlers that set properties directly | Call one domain method and map its `Result` |
| EF Core attributes or `DbContext` in the model | Mapping in `Storage/` |
| An invariant as an unnamed `if`, or a `throw` | A named `Guard` or `Effect` rule, refused as a `Result` |
| A root, entity or domain event with no base type or marker | Derive from its base or implement `IDomainEvent`, or the code level misreads it or leaves it out |

## Notifications

How an app tells a user something happened: by email, push or in-app.

### Shape

```mermaid
sequenceDiagram
    participant H as Handler
    participant DB as Module database
    participant W as Notification worker
    participant C as Channel (mail, push)
    participant U as Client
    H->>DB: save state change + Notification row (one transaction)
    W->>DB: claim due notifications
    W->>C: send
    alt sent
        W->>DB: mark sent
    else failed
        W->>DB: schedule retry with backoff
    end
    C-->>U: push carries a nudge only
    U->>U: re-read through the normal API
```

### Rules

- A notification is a stored record (recipient, kind, payload reference, status, attempts,
  next attempt), written in the same transaction as the change that caused it.
- A background worker (a hosted service in the module's [Api](adr/0007-http-api.md#api)) sends due
  notifications and retries with backoff; after the last attempt the record is marked failed
  and logged.
- Sending is idempotent: the record id is the deduplication key at the channel.
- A push message carries only a nudge (kind and id), never the data; the client re-reads
  through the API under its own authorization (ADR 0008).
- Each channel is a port (`INotificationChannel`) with one adapter per provider; the
  provider is the app's choice, recorded in its own ADR, with a [harness](adr/0010-testing.md#test-harness)
  stand-in for local runs.
- User preferences (which kinds, which channels) live in the module that owns the user.

## File storage

How a module stores files: uploads, generated documents, images.

### Port and adapter

```csharp
public interface IFileStorage
{
    Task<FileRef> SaveAsync(string container, Stream content, string contentType, CancellationToken ct);
    Task<Stream?> OpenAsync(FileRef file, CancellationToken ct);
    Task DeleteAsync(FileRef file, CancellationToken ct);
}

public sealed record FileRef(string Container, string Name);
```

The port lives in the module and the Azure Blob Storage adapter in its `Storage/` folder. Aspire
hosts the storage locally:

```csharp
var blobs = builder.AddAzureStorage("storage").RunAsEmulator().AddBlobs("orders-files");
api.WithReference(blobs);
```

### Rules

- Application code depends only on `IFileStorage`; no SDK type crosses the port.
- A file cannot join the database transaction, so no handler writes one inside it;
  [ADR 0005](adr/0005-persistence-and-messaging.md#inside-the-transaction) says when it is written.
- File metadata (owner, name, size, content type, `FileRef`) lives in the module's own
  database; the blob holds only the bytes.
- Blob names are generated (a `Guid`), never the uploaded file name.
- Clients download through the Api, or through a short-lived read-only SAS the Api issues
  after its authorization check (ADR 0008); containers are never public.
- The adapter authenticates with managed identity (ADR 0002).
- Upload size and content type are validated at the edge before the stream is read.
