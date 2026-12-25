---
title: "09 Architecture Decisions"
date: 2026-12-25
status: Accepted
tags: [arc42, adr, index, numbering]
---
# 09 Architecture Decisions

The decisions every application starts from, one ADR per concern in [adr/](adr/). A
project links them and records only its own choices — database, broker, identity provider and
host pattern of the UI — as its own ADRs.

The numbers follow the reading order, in four groups: how the solution is set up, one use case from
storage to screen, the concerns that cut across it, and the rest. A record proposed beside an accepted
one keeps that one's number with a letter.

| ADR | Concern | Status | Standing choice |
|---|---|---|---|
| **Solution setup** | | | |
| [0001](adr/0001-platform-and-build.md) | Platform and Build | Accepted | The newest GA .NET, STS releases included, and one build policy with warnings as errors |
| [0002](adr/0002-package-management.md) | Package Management | Accepted | Central Package Management with lock files, a 72-hour publish age except for our own packages, build files inherited from the root |
| [0003](adr/0003-aspire-configuration-and-infrastructure.md) | Aspire, Configuration and Infrastructure | Accepted | Aspire is mandatory; its parameters hold settings and secrets; the AppHost is the infrastructure code |
| [0004](adr/0004-solution-structure.md) | Solution Structure | Accepted | A modular monolith with one file per use case, a `Contracts` project per module, storage inside the module, root `tests/` |
| **Persistence to frontend** | | | |
| [0005](adr/0005-persistence.md) | Persistence | Accepted | EF Core, a concurrency token per aggregate, a command handler that saves its unit of work, queries that project from `IReadOnly<T>` over a read-only context |
| [0005a](adr/0005a-shared-transaction-across-modules.md) | Shared Transaction Across Modules | Proposed | Modules in one database, a schema each, commit a cross-module step in one transaction; queries read through a read-only context |
| [0005b](adr/0005b-local-first-persistence.md) | Local-First Persistence | Proposed | A local-first app keeps its modules in one SQLite file and migrates it at start, additively |
| [0006](adr/0006-domain-layer.md) | Domain Layer | Accepted | Rich aggregates on `JSdotNet.Domain` that check named rules and return a `Result` |
| [0006a](adr/0006a-immutable-domain-layer.md) | Immutable Domain Layer | Proposed | A trial for new apps: behaviours return the next state of an immutable aggregate |
| [0007](adr/0007-application-layer.md) | Application Layer | Accepted | Hand-written CQRS handlers returning a `Result<T>` union, a pipeline per kind of tracing, validation and errors, and a command handler that saves its own unit of work |
| [0008](adr/0008-messaging.md) | Messaging | Accepted | Domain events handled inside the save; an outbox and integration events only for a `[Durable]` handler; change notices to the screens after the commit |
| [0009](adr/0009-http-api.md) | HTTP API | Accepted | Minimal APIs mapped in the use case's file, native OpenAPI and Scalar, Problem Details for every error |
| [0010](adr/0010-frontend.md) | Frontend | Accepted | Blazor components in one Razor Class Library, hosted as server, WebAssembly, static site or MAUI Blazor Hybrid, with a typed client over each module's `.Contracts` |
| **Cross-cutting concerns** | | | |
| [0011](adr/0011-security.md) | Security | Accepted | An external OIDC identity provider, full JWT validation, zero-trust authorization policies |
| [0012](adr/0012-observability.md) | Observability | Accepted | OpenTelemetry from ServiceDefaults, use cases logged by the pipeline, sampling and caps against the Application Insights limits, alerts from the AppHost that open a GitHub issue |
| [0013](adr/0013-resilience.md) | Resilience | Draft | The standard HTTP resilience handler, retrying only what is safe to repeat, and Polly only in non-HTTP adapters |
| [0014](adr/0014-testing.md) | Testing | Accepted | xUnit v3 on Microsoft Testing Platform, NSubstitute and Bogus, bUnit for components, `WebApplicationFactory`, Playwright E2E in C# on `Aspire.Hosting.Testing` |
| **Remaining** | | | |
| [0015](adr/0015-scripts.md) | Scripts | Accepted | PowerShell 7 to run commands, a C# file-based app for logic |
| [0016](adr/0016-setting-up-mcp.md) | Setting Up MCP | Accepted | C# SDK 2.x, stateless Streamable HTTP in the Api host, OAuth 2.1, audited |
| [0016a](adr/0016a-mcp-server-in-a-local-first-app.md) | MCP Server in a Local-First App | Proposed | A desktop app hosts the server in process on loopback, with a scoped grant per agent |
| [0017](adr/0017-agents-in-applications.md) | Agents in Applications | Proposed | Microsoft Agent Framework on `Microsoft.Extensions.AI`, Foundry models behind one adapter |
| [0019](adr/0019-generated-c4-model.md) | Generated C4 Model | Accepted | The C4 containers, components and code levels generated from the code by `jsdotnet-c4` |
