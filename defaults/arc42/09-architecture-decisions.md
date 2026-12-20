---
title: "09 Architecture Decisions"
date: 2026-12-20
status: Accepted
tags: [arc42, adr, index, numbering]
---
# 09 Architecture Decisions

The decisions every application starts from, one ADR per concern in [adr/](adr/). A
project links them and records only its own choices — database, broker, identity provider and
frontend framework — as its own ADRs.

The rows are in reading order: the platform, the solution, then one use case from storage to screen. A
number belongs to its concern and never changes, so the numbers do not follow that order.

| ADR | Concern | Standing choice |
|---|---|---|
| [0001](adr/0001-platform-and-build.md) | Platform and Build | The newest GA .NET, STS releases included, and one build policy with warnings as errors |
| [0016](adr/0016-package-management.md) | Package Management | Central Package Management with lock files, a 72-hour publish age except for our own packages, build files inherited from the root |
| [0017](adr/0017-scripts.md) | Scripts | PowerShell 7 to run commands, a C# file-based app for logic |
| [0002](adr/0002-aspire-configuration-and-infrastructure.md) | Aspire, Configuration and Infrastructure | Aspire for every app; its parameters hold settings and secrets; the AppHost is the infrastructure code; Azure Container Apps hosts |
| [0003](adr/0003-solution-structure.md) | Solution Structure | A modular monolith with one file per use case, a `Contracts` project per module, storage inside the module, root `tests/` |
| [0004](adr/0004-observability.md) | Observability | OpenTelemetry from ServiceDefaults, `[LoggerMessage]` logging, Azure Monitor when deployed, with alerts modelled in the AppHost |
| [0018](adr/0018-resilience.md) | Resilience | The standard HTTP resilience handler, and Polly only in non-HTTP adapters |
| [0005](adr/0005-persistence.md) | Persistence | EF Core only, a concurrency token per aggregate, one transaction per command, queries through a read port |
| [0019](adr/0019-messaging.md) | Messaging | Domain events handled inside the transaction; an outbox and integration events only for a `[Durable]` handler |
| [0015](adr/0015-domain-layer.md) | Domain Layer | Rich aggregates on `JSdotNet.Domain` that check named rules and return a `Result`. **Proposed, a trial for new apps:** immutable aggregates |
| [0006](adr/0006-application-layer.md) | Application Layer | Hand-rolled CQRS handlers returning a `Result<T>` union, each in one pipeline: tracing, validation, errors, unit of work, events |
| [0007](adr/0007-http-api.md) | HTTP API | Minimal APIs mapped in the use case's file, native OpenAPI and Scalar, Problem Details for every error |
| [0008](adr/0008-security.md) | Security | An external OIDC identity provider, full JWT validation, zero-trust authorization policies |
| [0009](adr/0009-frontend.md) | Frontend | Blazor components in one Razor Class Library, hosted for web and by MAUI, with a generated OpenAPI client |
| [0010](adr/0010-testing.md) | Testing | xUnit v3 on Microsoft Testing Platform, NSubstitute and Bogus, bUnit for components, `WebApplicationFactory`, Playwright E2E in C# on `Aspire.Hosting.Testing` |
| [0011](adr/0011-setting-up-mcp.md) | Setting Up MCP | C# SDK 2.x, stateless Streamable HTTP in the Api host, OAuth 2.1, audited |
| [0012](adr/0012-agents-in-applications.md) | Agents in Applications | Microsoft Agent Framework on `Microsoft.Extensions.AI`, Foundry models behind one adapter |
| [0013](adr/0013-agent-ready-repository.md) | Agent-Ready Repository | One `AGENTS.md` wrapped per host, path-scoped rules, this server through `dnx` |
| [0014](adr/0014-generated-c4-model.md) | Generated C4 Model | The C4 containers, components and code levels generated from the code by `jsdotnet-c4` |
