---
title: "05 Building Block View"
date: 2026-12-20
status: Accepted
tags: [arc42, solution-structure, modular-monolith, feature-slices, naming, slnx]
---
# 05 Building Block View

The one solution structure for an application (ADR 0003): a modular monolith with
feature slices per module. A small app is the same shape with one module. Each part's rules
live with the ADR or chapter that decides them, the parts pulled in whole on their own
building-block pages (table below); the C4 seed a project starts from is
[workspace.dsl](workspace.dsl), whose container, component and code levels are generated
from this structure (ADR 0014).

`Company.Product` is the placeholder throughout; `Orders` stands for a module.

## Level 1: the solution

```text
Company.Product/
├── src/
│   ├── App/                                    # the UI, when there is one (ADR 0009)
│   │   ├── Company.Product.App.Components/     # Razor Class Library: every page and component
│   │   ├── Company.Product.App.Web/            # Blazor Web App host
│   │   └── Company.Product.App.Maui/           # MAUI Blazor Hybrid host, for desktop and phone
│   ├── Aspire/
│   │   ├── Company.Product.AppHost/            # ADR 0002
│   │   ├── Company.Product.MauiServiceDefaults/  # with App.Maui only
│   │   ├── Company.Product.MigrationRunner/    # applies every module's migrations, then exits
│   │   └── Company.Product.ServiceDefaults/    # ADR 0004
│   ├── Core/
│   │   └── Company.Product.Core/               # handler interfaces and the handler pipeline
│   ├── Harness/                                # ADR 0010
│   │   └── Company.Product.Harness.{Service}/
│   ├── Shared/
│   │   └── Company.Product.IntegrationEvents/  # cross-module event contracts (ADR 0005)
│   └── {Module}/                               # one folder per module: ADR 0003
│       ├── Company.Product.{Module}/           # Domain/, Storage/ and one file per use case
│       ├── Company.Product.{Module}.Contracts/ # what other code sends, and the specs
│       └── Company.Product.{Module}.Api/       # ADR 0007
├── tests/                                      # tests live here only (ADR 0010)
│   ├── Company.Product.{Module}.UnitTests/
│   ├── Company.Product.{Module}.IntegrationTests/
│   ├── Company.Product.ArchitectureTests/
│   └── Company.Product.E2ETests/               # Playwright, when there is a UI
├── .github/                                    # building-blocks/pipeline.md
├── Directory.Build.props
├── Directory.Packages.props
├── global.json
└── Company.Product.slnx
```

## Parts

| Part | Responsibility | Decided in |
|---|---|---|
| Module | One business capability: its domain, use cases, storage and contract | [ADR 0003 Module](adr/0003-solution-structure.md#module) |
| Domain model | Aggregates, entities and value objects that guard the invariants | [08 Domain model](08-crosscutting-concepts.md#domain-model) |
| Results | The `Result` union every layer returns, its errors and their HTTP status | [building-blocks/results.md](building-blocks/results.md) |
| Handler pipeline | The decorators around every handler: tracing, validation, errors, unit of work, events | [building-blocks/handler-pipeline.md](building-blocks/handler-pipeline.md) |
| Api | The module's host: its route group, policies, Problem Details, OpenAPI | [ADR 0007 Api](adr/0007-http-api.md#api) |
| Storage | EF Core persistence of one module, in its `Storage/` folder: repositories, read ports, migrations, the unit of work, and an outbox when a handler is `[Durable]` | [ADR 0005 Data provider](adr/0005-persistence-and-messaging.md#data-provider) |
| AppHost and ServiceDefaults | The Aspire model of every resource, locally and in Azure; telemetry, health checks, service discovery and resilience for every service | [ADR 0002 AppHost](adr/0002-aspire-configuration-and-infrastructure.md#apphost), [ADR 0004 ServiceDefaults](adr/0004-observability-and-resilience.md#servicedefaults) |
| Test harness | `Fake*` adapters and harness services that stand in for external systems | [ADR 0010 Test harness](adr/0010-testing.md#test-harness) |
| Notifications | Stored notifications sent and retried by a background worker | [08 Notifications](08-crosscutting-concepts.md#notifications) |
| File storage | An `IFileStorage` port with a Blob Storage adapter | [08 File storage](08-crosscutting-concepts.md#file-storage) |
| CI/CD pipeline | The GitHub Actions workflows and Dependabot that take a change to every environment | [building-blocks/pipeline.md](building-blocks/pipeline.md) |

## Dependency rules

```mermaid
flowchart TD
    AppHost -.orchestrates.-> Api
    Api --> Module
    Api --> ServiceDefaults
    Module --> Contracts
    Module --> Core
    Module --> ServiceDefaults
    Module -->|other module| OtherContracts["Other module's Contracts"]
    Module --> IntegrationEvents
```

- A module references another module only through its `Contracts` project or an
  integration event, never its implementation, storage or tables.
- `Contracts` references nothing of its own module; it holds the commands and queries other code
  sends, `I…Spec` interfaces and wire records.
- Nothing under `Domain/` uses EF Core, ASP.NET Core, `Storage/` or a use case. Only `Storage/`
  uses EF Core; the Api registers the `DbContext`.
- A module references ServiceDefaults only for `ToProblem()`
  ([Results](building-blocks/results.md#from-errortype-to-a-status)).
- A separate `Data.{Provider}` project exists only when two hosts with different technology share
  the module's domain ([ADR 0005](adr/0005-persistence-and-messaging.md#when-storage-is-a-project-of-its-own)).
- Architecture tests in `Company.Product.ArchitectureTests` enforce every rule above; each
  production project carries an `AssemblyReference` marker type for them.

## Naming

| Artifact | Pattern | Example |
|---|---|---|
| Project | `{Company}.{Product}[.{Module}][.{Part}]` | `Company.Product.Orders.Contracts` |
| Module folder | The module name alone | `Orders/` |
| Area folder | The aggregate's plural; left out when the module has one area of its own name | `Work/Tasks/` |
| Use case | A static class and its file, verb first | `SubmitOrder` in `SubmitOrder.cs` |
| Inside a use case | `Command` or `Query`, `Response`, `Handler`, `Tool` | `SubmitOrder.Command` |
| Command sent by other code | `{UseCase}Command` and `{UseCase}Response` in `Contracts` | `SubmitOrderCommand` |
| Spec interface | `I{Behaviour}Spec` in `Contracts` | `IAddOrderLineSpec` |
| Ports to storage | `I{Aggregate}Repository` for commands, `I{Aggregate}Reads` for queries | `IOrderRepository`, `IOrderReads` |
| Module registration | `Add{Module}Module` | `AddOrdersModule` |
| Endpoint mapping | `Map{UseCase}` on the use-case class | `MapSubmitOrder` |
| Test project | `{Project}.UnitTests` / `.IntegrationTests` | `Company.Product.Orders.UnitTests` |

`.slnx` is the only solution file; its solution folders mirror `src/` and `tests/`.

## Anti-patterns

- A second, "simple" solution profile, or a module-local test project inside `src/`.
- Storage shared by several modules, or a module reading another module's tables.
- EF Core entities, provider types or service interfaces in `Contracts`.
- Business logic in an endpoint, handler or repository.
- One `Contracts` project for the whole solution.
- A `DataTransferObjects/` folder, a mapper per aggregate, or a façade in front of a handler.
- A query handler that loads an aggregate, or a repository that opens its own transaction.
- An outbox in a module that has no `[Durable]` handler.
- A handler registered outside the pipeline, or a caller that validates a command itself.
