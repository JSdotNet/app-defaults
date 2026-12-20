---
title: "ADR 0002: Aspire, Configuration and Infrastructure"
date: 2026-12-20
status: Accepted
tags: [aspire, apphost, configuration, options, secrets, managed-identity, data-protection, infrastructure-as-code, bicep, azure-identity, azure-container-apps, deployment, adr, orchestration, c4, aspire-map]
---
# ADR 0002: Aspire, Configuration and Infrastructure

## Context

Apps that run differently on a laptop, in CI and in Azure drift apart, and every second tool
(a start script, hand-written Bicep, a portal change) is another place that drifts. Aspire 17
makes the AppHost the one model of an app's resources from local run to deployment. It also
deprecates the project SDK and `AddProject` that earlier AppHosts used, and lets a team share
templates, integrations and agent skills from one Git repository.

## Decision

**Aspire 17 is mandatory for every app**, single-service ones included.

- The AppHost is a `Microsoft.NET.Sdk` project that references `Aspire.Hosting.AppHost` and
  `Aspire.Hosting.Dotnet`, and adds projects by path with `AddDotnetProject`.
  `Aspire.AppHost.Sdk`, `AddProject` and `AddCSharpApp` are obsolete; their diagnostics are
  never suppressed (ADR 0001).
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- Every frontend resource calls `.WithBrowserLogs()`.
- Routine development actions (reset or seed a database, clear a cache) are AppHost resource
  commands (`WithCommand`), not ad-hoc scripts.
- MCP servers that an integration adds for a resource are development-only and read-only, and
  are never deployed.
- Shared templates, hosting integrations and agent skills come from this repository as the
  team's Aspire config source; there is no per-solution `Aspire.Extensions` project.

```csharp
var builder = DistributedApplication.CreateBuilder(args);
builder.AddDotnetProject("orders-api", "../Orders/Company.Product.Orders.Api/Company.Product.Orders.Api.csproj");
builder.Build().Run();
```

**Configuration and secrets.**

- Configuration binds to options classes with validation and `ValidateOnStart()`; feature code
  never reads raw `IConfiguration` keys.
- Aspire parameters are the source of settings and secrets; secrets are set per environment
  with `aspire secret set --environment`. Nothing secret is committed.
- Managed identity wherever the target supports it, instead of a key or connection secret. Code
  that needs a credential takes it from `Azure.Identity`, never from a key in configuration.
- Tokens the app must keep are protected with Data Protection; API tokens are stored only as
  hashes.

**Infrastructure.** Aspire is the infrastructure code. `aspire publish` generates the Bicep
and `aspire deploy` applies it with per-environment parameters. There is no second IaC tool
and no portal change; a resource Aspire cannot model yet is added through the AppHost's
customization hooks. Alert rules are modelled in the AppHost and deploy with it.

**Hosting.** Deployed apps run on Azure Container Apps, modelled in the AppHost with
`Aspire.Hosting.Azure.AppContainers`. An app that needs another host records that in its own ADR.

### AppHost

`Company.Product.AppHost` is the one model of every resource the app needs, from `aspire run`
on a laptop to `aspire deploy` in Azure.

#### Project

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Aspire.Hosting.AppHost" />
    <PackageReference Include="Aspire.Hosting.Dotnet" />
    <PackageReference Include="Aspire.Hosting.PostgreSQL" />
    <PackageReference Include="Aspire.Hosting.Maui" />
    <PackageReference Include="Aspire.Hosting.DevTunnels" />
  </ItemGroup>
</Project>
```

Versions come from `Directory.Packages.props` (ADR 0001). `Aspire.AppHost.Sdk`, `AddProject`
and `AddCSharpApp` are obsolete, and their diagnostics are never suppressed.

#### Program.cs

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("postgres").AddDatabase("orders-db");

var migrations = builder
    .AddDotnetProject("orders-migrations", "../Company.Product.MigrationRunner/Company.Product.MigrationRunner.csproj")
    .WithReference(db).WaitFor(db);

var api = builder
    .AddDotnetProject("orders-api", "../../Orders/Company.Product.Orders.Api/Company.Product.Orders.Api.csproj")
    .WithReference(db).WaitForCompletion(migrations)
    .WithCommand("reset-db", "Reset database", ResetDatabaseAsync);

builder.AddDotnetProject("app", "../../App/Company.Product.App.Web/Company.Product.App.Web.csproj")
    .WithReference(api).WaitFor(api)
    .WithBrowserLogs();

// Only when the app ships to desktop or phone (ADR 0009).
var tunnel = builder.AddDevTunnel("app-tunnel")
    .WithAnonymousAccess()
    .WithReference(api.GetEndpoint("https"));

var maui = builder.AddMauiProject("app-maui", "../../App/Company.Product.App.Maui/Company.Product.App.Maui.csproj");
maui.AddWindowsDevice().WithReference(api);
maui.AddAndroidEmulator().WithOtlpDevTunnel().WithReference(api, tunnel);

builder.Build().Run();
```

#### The container map

`.devbook/arc42/c4/aspire-map.json` maps each resource to the C4 container it is, and is the
only hand-written input of the generated container level (ADR 0014). Resources sharing an
`element` fold into one container; `drop` leaves resources out of the view.

```json
{
  "drop": ["*-browser-logs"],
  "resources": {
    "orders-api":        { "element": "orders.api", "name": "Company.Product.Orders.Api", "description": "HTTP edge of the Orders module.", "technology": "ASP.NET Core Minimal APIs" },
    "orders-migrations": { "element": "orders.migrations", "name": "MigrationRunner", "description": "Applies every module's migrations, then exits.", "technology": ".NET worker" },
    "postgres":          { "element": "orders.db", "name": "orders-db", "description": "The Orders module's schema, outbox and notifications.", "technology": "PostgreSQL" },
    "orders-db":         { "element": "orders.db" },
    "orders-files":      { "element": "orders.files", "name": "orders-files", "description": "File bytes behind IFileStorage.", "technology": "Azure Blob Storage" },
    "app":               { "element": "orders.app", "name": "App", "description": "The web UI under src/App/.", "technology": "Blazor Web App" },
    "app-maui":          { "element": "orders.app-maui", "name": "App.Maui", "description": "The desktop and phone UI under src/App/.", "technology": ".NET MAUI Blazor Hybrid" }
  }
}
```

#### Rules

- Projects are added by path with `AddDotnetProject`; the Blazor web host too, with
  `.WithBrowserLogs()`. The MAUI host is added with `AddMauiProject` and one device per target
  platform, never a `ProjectReference`; iOS and Android reach the API through a dev tunnel
  (ADR 0009).
- Migrations run in `Company.Product.MigrationRunner`, a worker that applies every module's
  migrations and exits; each Api waits for its completion (ADR 0005).
- Settings and secrets are Aspire parameters; nothing secret is committed.
- Routine development actions are resource commands (`WithCommand`), not scripts.
- A [harness](0010-testing.md#test-harness) service can be started in place of an external one for local
  runs.
- Resources Aspire cannot model are added through its customization hooks, never a second IaC
  tool; alert rules are modelled here too.
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- The E2E suite starts this host on its own ports per worktree, never a hard-coded one
  (ADR 0010).
- A resource added, renamed or removed changes `aspire-map.json` in the same pull request
  (ADR 0014).

## Consequences

### Positive

- One model runs the app locally, in tests and in Azure; agents and people inspect it with the
  same `aspire` commands.
- Invalid configuration fails at startup, and no secret lives in source or in plain storage.
- New apps get the shared templates, integrations and skills from one place.

### Negative

- Every app, however small, carries an AppHost.
- Existing AppHosts migrate `AddProject` calls by hand; `aspire update` does not rewrite them.
- Infrastructure limited to what Aspire models or its hooks allow.
- The hosting default ties a deployed app to Azure.

## References

- [What's new in Aspire 17](https://aspire.dev/whats-new/aspire-17/)
- [Upgrade Aspire](https://aspire.dev/whats-new/upgrade-aspire/)
- [Options pattern](https://learn.microsoft.com/dotnet/core/extensions/options)
- ADR 0001: Platform and Build
- ADR 0004: Observability and Resilience
