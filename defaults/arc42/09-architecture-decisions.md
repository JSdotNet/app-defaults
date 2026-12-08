---
title: "09 Architecture Decisions"
date: 2026-12-09
status: Accepted
tags: [arc42, adr, index, numbering, retired]
---
# 09 Architecture Decisions

The decisions every JSdotNet application starts from, one ADR per concern in [adr/](adr/). A
project links them and records only its own choices — database, broker, identity provider and
frontend framework — as its own ADRs.

| ADR | Concern | Standing choice |
|---|---|---|
| [0001](adr/0001-platform-and-build.md) | Platform and Build | The newest GA .NET, `.slnx`, Central Package Management with lock files, warnings as errors, C# file-based scripts |
| [0002](adr/0002-aspire-configuration-and-infrastructure.md) | Aspire, Configuration and Infrastructure | Aspire 17 for every app; Aspire parameters and secrets; the AppHost is the infrastructure code |
| [0003](adr/0003-solution-structure.md) | Solution Structure | A modular monolith with feature slices, `Data.{Provider}` projects, root `tests/` |
| [0004](adr/0004-http-api.md) | HTTP API | Minimal APIs with endpoint classes, native OpenAPI and Scalar, Problem Details for every error |
| [0005](adr/0005-application-layer.md) | Application Layer | Hand-rolled CQRS handlers returning a `Result<T>` union |
| [0006](adr/0006-persistence-and-messaging.md) | Persistence and Messaging | EF Core only, a concurrency token per aggregate, integration events through a transactional outbox |
| [0007](adr/0007-observability-and-resilience.md) | Observability and Resilience | OpenTelemetry and the standard resilience handler from ServiceDefaults, `[LoggerMessage]` logging |
| [0008](adr/0008-security.md) | Security | An external OIDC identity provider, full JWT validation, zero-trust authorization policies |
| [0009](adr/0009-frontend.md) | Frontend | Its own app under `src/App/`, a generated OpenAPI client, Blazor components in one Razor Class Library |
| [0010](adr/0010-testing.md) | Testing | xUnit v3 on Microsoft Testing Platform, NSubstitute and Bogus, `WebApplicationFactory`, Playwright E2E |
| [0011](adr/0011-setting-up-mcp.md) | Setting Up MCP | C# SDK 2.x, stateless Streamable HTTP in the Api host, OAuth 2.1, audited |
| [0012](adr/0012-agents-in-applications.md) | Agents in Applications | Microsoft Agent Framework on `Microsoft.Extensions.AI`, Foundry models behind one adapter |
| [0013](adr/0013-agent-ready-repository.md) | Agent-Ready Repository | One `AGENTS.md` wrapped per host, path-scoped rules, this server through `dnx` |
| [0014](adr/0014-generated-c4-model.md) | Generated C4 Model | The C4 containers, components and code levels generated from the code by `jsdotnet-c4` |
| [0015](adr/0015-immutable-domain-layer.md) | Immutable Domain Layer | **Proposed, a trial for new apps:** immutable records, behaviours returning new state plus events, the use case saving with the expected version |

## Retired numbers

The ADRs were consolidated into the set above. The old numbers 0001 to 0019 are retired and
never reused; this table maps each old ADR to the one that replaces it. Git history keeps the old
text. ADRs 0010 to 0015 replace no old ADR.

| Old ADR | Old title | Replaced by |
|---|---|---|
| 0001 | Adopt .NET 10 as Target Framework | [0001: Platform and Build](adr/0001-platform-and-build.md) |
| 0002 | Central Package Management for .NET Solutions | [0001: Platform and Build](adr/0001-platform-and-build.md) |
| 0003 | Strong Recommendation to Adopt .NET Aspire for ASP.NET Web Services | [0002: Aspire, Configuration and Infrastructure](adr/0002-aspire-configuration-and-infrastructure.md) |
| 0004 | Standardize Result Objects for Expected Application Outcomes | [0005: Application Layer](adr/0005-application-layer.md) |
| 0005 | Modular Monolith Project Structure | [0003: Solution Structure](adr/0003-solution-structure.md) |
| 0006 | Recommendation to Implement CQRS for ASP.NET API Projects | [0005: Application Layer](adr/0005-application-layer.md) |
| 0007 | Recommend Minimal APIs Over Controller-Based APIs | [0004: HTTP API](adr/0004-http-api.md) |
| 0008 | Adopt Vertical Slice Architecture for Feature Organization | [0003: Solution Structure](adr/0003-solution-structure.md) |
| 0009 | Feature Slices Within Module Projects | [0003: Solution Structure](adr/0003-solution-structure.md) |
| 0010 | Adopt OpenTelemetry for Comprehensive Observability | [0007: Observability and Resilience](adr/0007-observability-and-resilience.md) |
| 0011 | Centralized Frontend Styling Variables | [0009: Frontend](adr/0009-frontend.md) |
| 0012 | Authentication with External Identity Providers | [0008: Security](adr/0008-security.md) |
| 0013 | Authorization & Zero Trust Security Model | [0008: Security](adr/0008-security.md) |
| 0014 | Persistence Strategy and Repository Boundaries | [0006: Persistence and Messaging](adr/0006-persistence-and-messaging.md) |
| 0015 | Resilience Strategy for Outbound Dependencies | [0007: Observability and Resilience](adr/0007-observability-and-resilience.md) |
| 0016 | Messaging and Integration-Event Delivery | [0006: Persistence and Messaging](adr/0006-persistence-and-messaging.md) |
| 0017 | HTTP Error Contract and Problem Details | [0004: HTTP API](adr/0004-http-api.md) |
| 0018 | Configuration and Options Binding | [0002: Aspire, Configuration and Infrastructure](adr/0002-aspire-configuration-and-infrastructure.md) |
| 0019 | C# Standalone Script Files | [0001: Platform and Build](adr/0001-platform-and-build.md) |
