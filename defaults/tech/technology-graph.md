---
title: "Technology Graph"
date: 2026-12-21
status: Accepted
tags: [tech, technology-graph, ratings, adopted, reviewing, hold, packages, tech-radar]
---
# Technology Graph

The default technology ratings: which technologies every application builds on, and
which it does not start using. Each rating is the outcome of one of
[the ADRs](../arc42/09-architecture-decisions.md) or building blocks, and of the versions in the golden-setup template's
[Directory.Packages.props](../../aspire/templates/app-defaults/Directory.Packages.props). When
this folder and an ADR disagree, the ADR wins and this folder is corrected.

## Layers

| File | Covers |
|---|---|
| [shared.md](shared.md) | The platform and the contracts every layer uses: .NET, C#, OpenAPI, OpenID Connect, OpenTelemetry, Structurizr DSL |
| [backend.md](backend.md) | The Api host, application layer, persistence, security, MCP and agents |
| [desktop-and-phone.md](desktop-and-phone.md) | The desktop and phone host of the UI app |
| [web.md](web.md) | The web UI app under `src/App/` |
| [testing.md](testing.md) | Test frameworks, doubles, data builders and runners |
| [tooling.md](tooling.md) | Orchestration, hosting, monitoring, CI/CD and build tooling |

Read this file first, then `shared.md`, then the layer files alphabetically, then
`testing.md` and `tooling.md`.

## Ratings

| Rating | Meaning in the defaults |
|---|---|
| `adopted` | The default for its role; a new app uses it without its own ADR. |
| `reviewing` | Being evaluated for a role an ADR leaves open. Not a default: an app that uses it records that in its own ADR. The review ends in `adopted`, `hold` or removal. |
| `hold` | Not used in a new app. An existing use is kept until the code around it is touched. |

A technology an ADR names as "watch" is not rated here; it stays in that ADR until a rewrite of it
reviews, adopts or holds the technology. The application's own `tech/`
folder rates what it picks on top of these defaults, such as its database provider, broker
and identity provider.

## Graph

Edges read "depends on"; each box is the layer file that rates the technology. The graph
draws the adopted technologies, and the ones under review with a dashed border; held ones are left
out.

```mermaid
graph LR
  subgraph shared[shared.md]
    dotnet[.NET 11] --> csharp[C# 15]
    openapi[OpenAPI 3.2]
    oidc[OpenID Connect]
    otel[OpenTelemetry] --> dotnet
    structurizr[Structurizr DSL]
  end
  subgraph backend[backend.md]
    aspnet[ASP.NET Core Minimal APIs]
    scalar[Scalar] --> aspnet
    kiota[Kiota]:::reviewing
    efcore[EF Core]
    validation[Microsoft.Extensions.Validation]
    domain[JSdotNet.Domain] --> results[JSdotNet.Results]
    jsvalidation[JSdotNet.Validation] --> domain
    jsvalidation --> validation
    handlers[JSdotNet.Handlers] --> jsvalidation
    unitofwork[JSdotNet.UnitOfWork]:::reviewing --> domain
    unitofwork --> efcore
    resilience[Microsoft.Extensions.Http.Resilience]
    discovery[Microsoft.Extensions.ServiceDiscovery]
    identity[Azure.Identity]
    blob[Azure Blob Storage] --> identity
    jwt[JwtBearer / Microsoft.Identity.Web]
    mcp[MCP C# SDK]
    meai[Microsoft.Extensions.AI]
    maf[Microsoft Agent Framework] --> meai
    signalr[ASP.NET Core SignalR] --> aspnet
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
    powershell[PowerShell 7]
    aca[Azure Container Apps] --> aspire
    monitor[Azure Monitor] --> aspire
    actions[GitHub Actions]
    dependabot[Dependabot] --> actions
    codeql[CodeQL] --> actions
  end
  subgraph testing[testing.md]
    xunit[xUnit v3 on MTP]
    nsub[NSubstitute] --> xunit
    nsubanalyzers[NSubstitute.Analyzers.CSharp] --> nsub
    bunit[bUnit] --> xunit
    coverage[Microsoft.Testing.Extensions.CodeCoverage] --> xunit
    bogus[Bogus] --> xunit
    testcontainers[Testcontainers] --> xunit
    netarch[NetArchTest] --> xunit
    fake[FakeTimeProvider]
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
  discovery --> dotnet
  identity --> dotnet
  scalar --> openapi
  kiota --> dotnet
  kiota --> openapi
  jwt --> aspnet
  jwt --> oidc
  mcp --> aspnet
  meai --> dotnet
  blazor --> aspnet
  maui --> blazor
  maui --> aspire
  xunit --> dotnet
  fake --> dotnet
  aspiretesting --> aspire
  bunit --> blazor
  c4 --> structurizr
  monitor --> otel
  classDef reviewing stroke-dasharray: 5 5
```

## Extending the graph

- Add a technology as one `## <Technology>` chapter in the layer that owns it, with its
  rating, version where one is pinned, what it depends on, and the ADR or building block behind the
  rating.
- A technology used by two layers goes in `shared.md`.
- Change the ADR first; this folder records its outcome.
- Add the node and its edges to the graph above in the same change.
- These files carry no devbook `meta` blocks, so the defaults do not depend on devbook's
  schema. A project's `.devbook/tech/` links a chapter here instead of repeating it.
