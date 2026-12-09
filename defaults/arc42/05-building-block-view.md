---
title: "05 Building Block View"
date: 2026-12-09
status: Accepted
tags: [arc42, solution-structure, modular-monolith, feature-slices, naming, slnx]
---
# 05 Building Block View

The one solution structure for a JSdotNet application (ADR 0003): a modular monolith with
feature slices per module. A small app is the same shape with one module. Each part's rules
live with the ADR or chapter that decides them, the pipeline on its own building-block page
(table below); the C4 seed a project starts from is
[workspace.dsl](workspace.dsl), whose container, component and code levels are generated
from this structure (ADR 0014).

`Company.Product` is the placeholder; `Contoso.Orders` is the worked example throughout.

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
│   │   └── Company.Product.ServiceDefaults/    # ADR 0007
│   ├── Core/
│   │   └── Company.Product.Core/               # ICommandHandler, IQueryHandler, Result<T>, domain markers
│   ├── Harness/                                # ADR 0010
│   │   └── Company.Product.Harness.{Service}/
│   ├── Shared/
│   │   └── Company.Product.IntegrationEvents/  # cross-module event contracts (ADR 0006)
│   └── {Module}/                               # one folder per module: ADR 0003
│       ├── Company.Product.{Module}/
│       ├── Company.Product.{Module}.Abstractions/
│       ├── Company.Product.{Module}.Api/       # ADR 0004
│       └── Company.Product.{Module}.Data.{Provider}/  # ADR 0006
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

Worked example, one module:

```text
Contoso.Orders/
├── src/
│   ├── App/
│   │   ├── Contoso.Orders.App.Components/
│   │   ├── Contoso.Orders.App.Web/
│   │   └── Contoso.Orders.App.Maui/
│   ├── Aspire/
│   │   ├── Contoso.Orders.AppHost/
│   │   ├── Contoso.Orders.MauiServiceDefaults/
│   │   ├── Contoso.Orders.MigrationRunner/
│   │   └── Contoso.Orders.ServiceDefaults/
│   ├── Core/Contoso.Orders.Core/
│   └── Orders/
│       ├── Contoso.Orders/
│       ├── Contoso.Orders.Abstractions/
│       ├── Contoso.Orders.Api/
│       └── Contoso.Orders.Data.Postgres/
├── tests/
│   ├── Contoso.Orders.UnitTests/
│   ├── Contoso.Orders.IntegrationTests/
│   ├── Contoso.Orders.ArchitectureTests/
│   └── Contoso.Orders.E2ETests/
└── Contoso.Orders.slnx
```

A one-module app whose module carries the product's name keeps the project names short
(`Contoso.Orders`, not `Contoso.Orders.Orders`). A second module adds a folder beside
`Orders/` (for example `Contoso.Orders.Invoicing`).

## Parts

| Part | Responsibility | Decided in |
|---|---|---|
| Module | One business capability: its domain, feature slices, data and contract | [ADR 0003 Module](adr/0003-solution-structure.md#module) |
| Domain model | Aggregates, entities and value objects that guard the invariants | [08 Domain model](08-crosscutting-concepts.md#domain-model) |
| Api | The module's HTTP edge: endpoint classes, validation, Problem Details, OpenAPI | [ADR 0004 Api](adr/0004-http-api.md#api) |
| `Data.{Provider}` | EF Core persistence, migrations and the outbox for one module | [ADR 0006 Data provider](adr/0006-persistence-and-messaging.md#data-provider) |
| AppHost | The Aspire model of every resource, locally and in Azure | [ADR 0002 AppHost](adr/0002-aspire-configuration-and-infrastructure.md#apphost) |
| ServiceDefaults | Telemetry, health checks, service discovery and resilience for every service | [ADR 0007 ServiceDefaults](adr/0007-observability-and-resilience.md#servicedefaults) |
| Test harness | `Fake*` adapters and harness services that stand in for external systems | [ADR 0010 Test harness](adr/0010-testing.md#test-harness) |
| Notifications | Stored notifications sent and retried by a background worker | [08 Notifications](08-crosscutting-concepts.md#notifications) |
| File storage | An `IFileStorage` port with a Blob Storage adapter | [08 File storage](08-crosscutting-concepts.md#file-storage) |
| Pipeline | The GitHub Actions workflows and Dependabot that take a change to every environment | [building-blocks/pipeline.md](building-blocks/pipeline.md) |

## Dependency rules

```mermaid
flowchart TD
    AppHost -.orchestrates.-> Api
    Api --> Module
    Api --> ServiceDefaults
    Module --> Abstractions
    Module --> Core
    Data["Data.{Provider}"] --> Module
    Module -->|other module| OtherAbstractions["Other module's Abstractions"]
    Module --> IntegrationEvents
```

- A module references another module only through its `Abstractions` project or an
  integration event, never its implementation, data project or tables.
- `Abstractions` references nothing of its own module; it holds DTO records and service ports.
- `Data.{Provider}` implements the module's repository ports; the module never references it.
  The Api composes both in its `Program.cs`.
- Domain and Api projects never reference EF Core.
- Architecture tests in `Company.Product.ArchitectureTests` enforce every rule above; each
  production project carries an `AssemblyReference` marker type for them.

## Naming

| Artifact | Pattern | Example |
|---|---|---|
| Project | `{Company}.{Product}[.{Module}][.{Layer}][.{Provider}]` | `Contoso.Orders.Data.Postgres` |
| Module folder | The module name alone | `Orders/` |
| Feature namespace | `{Module}.Features.{Feature}` | `Contoso.Orders.Features.SubmitOrder` |
| Command / query | `{Feature}Command` / `{Feature}Query` | `SubmitOrderCommand` |
| Handler | `{Feature}CommandHandler` / `{Feature}QueryHandler` | `SubmitOrderCommandHandler` |
| DTO | `{Entity}Dto`, `{Feature}Request` in `Abstractions.DataTransferObjects` | `OrderDto` |
| Module registration | `Add{Module}Module` | `AddOrdersModule` |
| Endpoint class | `{Feature}Endpoint` with `Map{Feature}` | `SubmitOrderEndpoint` |
| Test project | `{Project}.UnitTests` / `.IntegrationTests` | `Contoso.Orders.UnitTests` |

`.slnx` is the only solution file; its solution folders mirror `src/` and `tests/`.

## Anti-patterns

- A second, "simple" solution profile, or a module-local test project inside `src/`.
- One data project shared by several modules, or a module reading another module's tables.
- EF Core entities or provider types in `Abstractions`.
- Business logic in an endpoint, handler or data project.
- One `Abstractions` project for the whole solution.
