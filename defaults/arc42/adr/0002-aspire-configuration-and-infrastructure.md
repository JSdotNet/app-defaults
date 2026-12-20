---
title: "ADR 0002: Aspire, Configuration and Infrastructure"
date: 2026-12-20
status: Accepted
tags: [aspire, apphost, configuration, options, secrets, managed-identity, data-protection, infrastructure-as-code, bicep, azure-identity, azure-container-apps, deployment, adr, orchestration]
---
# ADR 0002: Aspire, Configuration and Infrastructure

Aspire is mandatory for every app: the AppHost is the one model of its resources, from a local run to
deployment, and the only infrastructure code.

## Why

- An app that runs differently on a laptop, in CI and in Azure drifts apart, and every second tool (a
  start script, hand-written Bicep, a portal change) is another place that drifts.
- One model runs the app locally, in tests and in Azure, and people and agents inspect it with the same
  `aspire` commands.
- Validated options stop a wrong configuration at startup.
- A team shares templates, integrations and agent skills from one Git repository through Aspire.

## Rejected

| Alternative | Why it lost |
|---|---|
| Docker Compose or a start script for local runs | A second model beside the one that deploys |
| Hand-written Bicep, Terraform or portal changes | They drift from what the app runs with locally |
| `Aspire.AppHost.Sdk` with `AddProject` | Obsolete; the AppHost is a plain `Microsoft.NET.Sdk` project |
| Read-only resource MCP servers | An agent could not set up the test case it has to verify |

## Consequences

- Every app, however small, carries an AppHost.
- Existing AppHosts migrate `AddProject` calls by hand; `aspire update` does not rewrite them.
- Infrastructure limited to what Aspire models or its hooks allow.
- The hosting default ties a deployed app to Azure.
- A resource MCP server that writes can spoil local data; the reset command restores it.

## How to apply

**Aspire** is in every app, single-service ones included. The defaults follow the newest release, today
Aspire 17; a newer one is checked against this page.

- The AppHost is a `Microsoft.NET.Sdk` project that references `Aspire.Hosting.AppHost` and
  `Aspire.Hosting.Dotnet`, and adds projects by path with `AddDotnetProject`.
  `Aspire.AppHost.Sdk`, `AddProject` and `AddCSharpApp` are obsolete; their diagnostics are
  never suppressed (ADR 0001).
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- Every frontend resource calls `.WithBrowserLogs()`.
- Routine development actions (reset or seed a database, clear a cache) are AppHost resource
  commands (`WithCommand`), not ad-hoc scripts.
- MCP servers that an integration adds for a resource run in development only and are never deployed.
  One may write, so an agent that verifies a change can set up its test case in the local database. It
  connects only to a resource the AppHost started for that run, never to a shared or deployed one.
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
customization hooks. Alert rules are modelled in the AppHost and deploy with it
([ADR 0004](0004-observability.md#alerts)).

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
    <PackageReference Include="JSdotNet.AppDefaults.Hosting" />
    <!-- plus one Aspire.Hosting.* integration per resource the app chose -->
  </ItemGroup>
</Project>
```

The first three packages are in every AppHost; `JSdotNet.AppDefaults.Hosting` is the
[Aspire Hosting](../building-blocks/aspire-hosting.md) building block with the team's resource defaults. The rest follow from the app's own choices: its database
([ADR 0005](0005-persistence.md)), a broker ([ADR 0019](0019-messaging.md)), or the desktop and phone
host ([ADR 0009](0009-frontend.md#the-maui-host-in-the-apphost)). Versions come from
`Directory.Packages.props` ([ADR 0016](0016-package-management.md)).

#### Program.cs

PostgreSQL stands for the database the app chose; another one changes the first statement only.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddDefaultsPostgres("postgres").AddDatabase("orders-db");

var migrations = builder
    .AddDotnetProject("orders-migrations", "../Company.Product.MigrationRunner/Company.Product.MigrationRunner.csproj")
    .WithReference(db).WaitFor(db);

var api = builder
    .AddDotnetProject("orders-api", "../../Orders/Company.Product.Orders.Api/Company.Product.Orders.Api.csproj")
    .WithReference(db).WaitForCompletion(migrations)
    .WithDefaultsHealthCheck()
    .WithCommand("reset-db", "Reset database", ResetDatabaseAsync);

builder.AddDotnetProject("app", "../../App/Company.Product.App.Web/Company.Product.App.Web.csproj")
    .WithReference(api).WaitFor(api)
    .WithBrowserLogs();

builder.Build().Run();
```

#### Rules

- Projects are added by path with `AddDotnetProject`; the Blazor web host too, with
  `.WithBrowserLogs()`. The MAUI host is
  [added its own way](0009-frontend.md#the-maui-host-in-the-apphost).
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
- A resource added, renamed or removed changes its entry in the
  [container map](../building-blocks/c4-generator.md#the-container-map) in the same pull request.

### Further reading

- [Upgrade Aspire](https://aspire.dev/whats-new/upgrade-aspire/)
- [Options pattern](https://learn.microsoft.com/dotnet/core/extensions/options)
- [What's new in Aspire](https://aspire.dev/whats-new/)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Resource MCP servers may write, locally only; the container map moved to its building block; the AppHost uses the Aspire Hosting building block; Azure Container Apps is the default host. | An agent sets up test cases through them; the hosting package had no page; every app chose its host again. |
| 2026-11-19 | Aspire for every app, as its only infrastructure code. | One model from laptop to Azure. |
