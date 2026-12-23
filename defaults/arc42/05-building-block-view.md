---
title: "05 Building Block View"
date: 2026-12-23
status: Accepted
tags: [arc42, building-blocks, jsdotnet-aspire-hosting, jsdotnet-domain, jsdotnet-handlers, jsdotnet-unitofwork, jsdotnet-results, jsdotnet-validation, modular-monolith]
---
# 05 Building Block View

The building blocks an application takes whole instead of writing itself. The solution they go into, with
its folders, dependency rules and names, is in [ADR 0004](adr/0004-solution-structure.md#solution-layout).

## Building blocks

| Block | Comes as | Gives the app |
|---|---|---|
| [Results](building-blocks/results.md) | `JSdotNet.Results` | The `Result` union every layer returns, its errors and their HTTP status |
| [Domain Rules](building-blocks/domain-rules.md) | `JSdotNet.Domain`, `JSdotNet.Domain.Testing` | Base types for the domain model, named rules tied to their devbook chapter, analyzers, and a proof per rule |
| [Validation](building-blocks/validation.md) | `JSdotNet.Validation`, `JSdotNet.Validation.Blazor` | A domain rule checked on a command or form, without a second copy |
| [Aspire Hosting](building-blocks/aspire-hosting.md) | `JSdotNet.Aspire.Hosting` | The team's hosting choices: databases on Azure or locally, Application Insights with its caps and alert rules, the `/health` check, set per environment by options |
| [Handler Pipeline](building-blocks/handler-pipeline.md) | `JSdotNet.Handlers` | Tracing, validation and errors around every handler, and the rules that keep commands and queries apart |
| [Unit of Work and Outbox](building-blocks/unit-of-work-and-outbox.md) | `JSdotNet.UnitOfWork` | The one save a command handler ends with, its domain event handlers, and the outbox for what runs after the commit |
| [C4 Generator](building-blocks/c4-generator.md) | `JSdotNet.Generators.C4`, run through `dnx` | The C4 containers, components and code, from the code itself |
| [CI/CD Pipeline](building-blocks/ci-cd-pipeline.md) | GitHub Actions workflows copied into `.github/` | The way of a change to every environment |

```mermaid
flowchart LR
    Pipeline["Handler Pipeline"] --> Validation --> Domain["Domain Rules"] --> Results
    Pipeline --> Domain
    Pipeline --> Results
    Pipeline --> UnitOfWork["Unit of Work and Outbox"] --> Domain
    C4["C4 Generator"] -->|reads the markers of| Domain
```

## Parts an app writes

| Part | Responsibility | Decided in |
|---|---|---|
| Module | One business capability: its domain, use cases, storage and contract | [ADR 0004 Module](adr/0004-solution-structure.md#module) |
| Domain model | Aggregates, entities and value objects that guard the invariants | [ADR 0006](adr/0006-domain-layer.md), [08 Domain model](08-crosscutting-concepts.md#domain-model) |
| Api | The module's host: its route group, policies, Problem Details, OpenAPI | [ADR 0009 Api](adr/0009-http-api.md#api) |
| Storage | EF Core persistence of one module: repositories, the read-only context, migrations and the unit of work | [ADR 0005 Data provider](adr/0005-persistence.md#data-provider) |
| Outbox | The module's outbox table, only with a `[Durable]` handler; the dispatcher comes from [Unit of Work and Outbox](building-blocks/unit-of-work-and-outbox.md#durable-event-handlers) | [ADR 0008 Outbox](adr/0008-messaging.md#outbox) |
| AppHost | The Aspire model of every resource, locally and in Azure | [ADR 0003 AppHost](adr/0003-aspire-configuration-and-infrastructure.md#apphost) |
| ServiceDefaults | Telemetry, health checks, service discovery and resilience for every service | [ADR 0012 ServiceDefaults](adr/0012-observability.md#servicedefaults) |
| Test harness | `Fake*` adapters and harness services that stand in for external systems | [ADR 0014 Test harness](adr/0014-testing.md#test-harness) |
| Notifications | Stored notifications sent and retried by a background worker | [08 Notifications](08-crosscutting-concepts.md#notifications) |
| File storage | An `IFileStorage` port with a Blob Storage adapter | [08 File storage](08-crosscutting-concepts.md#file-storage) |

A project starts its C4 model from [workspace.dsl](workspace.dsl), and the levels below the system context
are generated ([ADR 0019](adr/0019-generated-c4-model.md)).
