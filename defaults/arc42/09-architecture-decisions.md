---
title: "09 Architecture Decisions"
date: 2026-12-08
status: Accepted
tags: [arc42, architecture-decisions, adr, index]
---
# 09 Architecture Decisions

The decisions every JSdotNet application inherits, one ADR each under [adr/](adr/). This
chapter lists them; it never restates one. A project's own `09-architecture-decisions.md`
links this page and lists only its local ADRs, numbered from 0001 in its own `adr/` folder,
so name the set when citing one.

| ADR | Decides |
|---|---|
| [0001 Platform and Build](adr/0001-platform-and-build.md) | The .NET release, Central Package Management, lock files, warnings as errors, one `.editorconfig` |
| [0002 Aspire, Configuration and Infrastructure](adr/0002-aspire-configuration-and-infrastructure.md) | Aspire as the AppHost and the only infrastructure code; options, parameters and managed identity |
| [0003 Solution Structure](adr/0003-solution-structure.md) | The modular monolith with feature slices, `.slnx`, root `tests/` |
| [0004 HTTP API](adr/0004-http-api.md) | Minimal APIs, OpenAPI, edge validation, Problem Details, generated clients |
| [0005 Application Layer](adr/0005-application-layer.md) | Hand-rolled CQRS handlers, `Result<T>`, `TimeProvider` |
| [0006 Persistence and Messaging](adr/0006-persistence-and-messaging.md) | EF Core in `Data.{Provider}`, concurrency tokens, the migration runner, the outbox |
| [0007 Observability and Resilience](adr/0007-observability-and-resilience.md) | OpenTelemetry through ServiceDefaults, `[LoggerMessage]`, the resilience handler |
| [0008 Security](adr/0008-security.md) | External OIDC, zero-trust policies, audit, rate limiting |
| [0009 Frontend](adr/0009-frontend.md) | Blazor web and MAUI hosts over one component library |
| [0010 Testing](adr/0010-testing.md) | The test levels, the stack and evidence |
| [0011 Setting Up MCP](adr/0011-setting-up-mcp.md) | Stateless Streamable HTTP MCP servers with OAuth 2.1 |
| [0012 Agents in Applications](adr/0012-agents-in-applications.md) | Microsoft Agent Framework behind one adapter, human in the loop |
| [0013 Agent-Ready Repository](adr/0013-agent-ready-repository.md) | `AGENTS.md`, path-scoped rules, agent skills, `.mcp.json` |
| [0014 Generated C4 Model](adr/0014-generated-c4-model.md) | The C4 workspace whose levels are generated from the code |

Retired numbers 0001 to 0019 of the earlier set map to these in the
[ADR number map](adr/README.md).
