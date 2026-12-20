---
title: "Technology Graph"
date: 2026-12-20
status: Accepted
tags: [tech, technology-graph, ratings, adopted, hold, packages, tech-radar]
---
# Technology Graph

The default technology ratings: which technologies every application builds on, and
which it does not start using. Each rating is the outcome of one of
[the ADRs](../arc42/09-architecture-decisions.md) and of the versions in the golden-setup template's
[Directory.Packages.props](../../aspire/templates/app-defaults/Directory.Packages.props). When
this folder and an ADR disagree, the ADR wins and this folder is corrected.

## Layers

| File | Covers |
|---|---|
| [shared.md](shared.md) | The platform and the contracts every layer uses: .NET, C#, OpenAPI, OpenID Connect, OpenTelemetry |
| [backend.md](backend.md) | The Api host, application layer, persistence, security, MCP and agents |
| [desktop-and-phone.md](desktop-and-phone.md) | The desktop and phone host of the UI app |
| [web.md](web.md) | The web UI app under `src/App/` |
| [testing.md](testing.md) | Test frameworks, doubles, data builders and runners |
| [tooling.md](tooling.md) | Orchestration and build tooling |

Read this file first, then `shared.md`, then the layer files alphabetically, then
`testing.md` and `tooling.md`.

## Ratings

| Rating | Meaning in the defaults |
|---|---|
| `adopted` | The default for its role; a new app uses it without its own ADR. |
| `hold` | Not used in a new app. An existing use is kept until the code around it is touched. |

Candidates and trials are not rated here. A technology an ADR names as "watch" stays in that
ADR until a rewrite of it adopts or holds the technology. The application's own `tech/`
folder rates what it picks on top of these defaults, such as its database provider, broker
and identity provider.

## Graph

Edges read "depends on"; each box is the layer file that rates the technology. The graph
draws the adopted technologies; held ones have no edges.

```mermaid
graph LR
  subgraph shared[shared.md]
    dotnet[.NET 11] --> csharp[C# 15]
    openapi[OpenAPI 3.2]
    oidc[OpenID Connect]
    otel[OpenTelemetry] --> dotnet
  end
  subgraph backend[backend.md]
    aspnet[ASP.NET Core Minimal APIs]
    efcore[EF Core]
    validation[Microsoft.Extensions.Validation]
    domain[JSdotNet.Domain] --> results[JSdotNet.Results]
    jsvalidation[JSdotNet.Validation] --> domain
    jsvalidation --> validation
    resilience[Microsoft.Extensions.Http.Resilience]
    jwt[JwtBearer / Microsoft.Identity.Web]
    mcp[MCP C# SDK]
    meai[Microsoft.Extensions.AI]
    maf[Microsoft Agent Framework] --> meai
  end
  subgraph web[web.md]
    blazor[Blazor]
  end
  subgraph desktop[desktop-and-phone.md]
    maui[.NET MAUI Blazor Hybrid]
  end
  subgraph tooling[tooling.md]
    aspire[Aspire 17]
    c4[JSdotNet.Generators.C4] --> aspire
  end
  subgraph testing[testing.md]
    xunit[xUnit v3 on MTP]
    nsub[NSubstitute] --> xunit
    bogus[Bogus] --> xunit
    testcontainers[Testcontainers] --> xunit
    netarch[NetArchTest] --> xunit
    fake[FakeTimeProvider]
    playwright[Playwright Test]
    aspiretesting[Aspire testing] --> xunit
    playwrightnet[Playwright for .NET] --> xunit
  end
  aspire --> dotnet
  aspnet --> dotnet
  aspnet --> openapi
  efcore --> dotnet
  validation --> dotnet
  results --> dotnet
  results --> csharp
  resilience --> dotnet
  jwt --> aspnet
  jwt --> oidc
  mcp --> aspnet
  meai --> dotnet
  blazor --> aspnet
  maui --> blazor
  maui --> aspire
  xunit --> dotnet
  fake --> dotnet
  playwright --> aspire
  aspiretesting --> aspire
```

## Extending the graph

- Add a technology as one `## <Technology>` chapter in the layer that owns it, with its
  rating, version where one is pinned, what it depends on, and the ADR behind the rating.
- A technology used by two layers goes in `shared.md`.
- Change the ADR first; this folder records its outcome.
- Add the node and its edges to the graph above in the same change.
- These files carry no devbook `meta` blocks, so the defaults do not depend on devbook's
  schema. A project's `.devbook/tech/` links a chapter here instead of repeating it.
