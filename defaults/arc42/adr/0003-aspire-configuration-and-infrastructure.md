---
title: "ADR 0003: Aspire, Configuration and Infrastructure"
date: 2026-12-23
status: Accepted
tags: [aspire, apphost, configuration, options, secrets, managed-identity, data-protection, infrastructure-as-code, bicep, azure-identity, deployment, mcp, adr, orchestration]
---
# ADR 0003: Aspire, Configuration and Infrastructure

Aspire is mandatory: the AppHost is the one model of its resources, from a local run to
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

- The app carries an AppHost, however small it is.
- Existing AppHosts migrate `AddProject` calls by hand; `aspire update` does not rewrite them.
- Infrastructure limited to what Aspire models or its hooks allow.
- A resource MCP server that writes can spoil local data; the reset command restores it.

## How to apply

**Aspire** is in the app, even when it is a single service. The defaults follow the newest release, today
Aspire 17; a newer one is checked against this page.

- The AppHost is a `Microsoft.NET.Sdk` project that references `Aspire.Hosting.AppHost` and
  `Aspire.Hosting.Dotnet`, and adds projects by path with `AddDotnetProject`.
  `Aspire.AppHost.Sdk`, `AddProject` and `AddCSharpApp` are obsolete; their diagnostics are
  never suppressed ([ADR 0001](0001-platform-and-build.md)).
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- Every frontend resource calls `.WithBrowserLogs()`.
- Routine development actions (reset or seed a database, clear a cache) are AppHost resource
  commands (`WithCommand`), not ad-hoc scripts.
- MCP servers that an integration adds for a resource run in development only and are never deployed.
  One may write, so an agent that verifies a change can set up its test case in the local database. It
  connects only to a resource the AppHost started for that run, never to a shared or deployed one.
- Shared templates, hosting integrations and agent skills come from this repository as the
  team's Aspire config source. Its resource defaults are `JSdotNet.Aspire.Hosting`
  ([Aspire Hosting](../building-blocks/aspire-hosting.md)); a solution adds no `Aspire.Extensions`
  project of its own.

```csharp
var builder = DistributedApplication.CreateBuilder(args);
builder.AddDotnetProject("orders-api", "../../Orders/Company.Product.Orders.Api/Company.Product.Orders.Api.csproj");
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
([ADR 0012](0012-observability.md#alerts)).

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
    <PackageReference Include="JSdotNet.Aspire.Hosting" />
    <!-- plus one Aspire.Hosting.* integration per resource the app chose -->
  </ItemGroup>
</Project>
```

The first three packages are in every AppHost; `JSdotNet.Aspire.Hosting` is the
[Aspire Hosting](../building-blocks/aspire-hosting.md) building block with the team's resource defaults. The rest follow from the app's own choices: its database
([ADR 0005](0005-persistence.md)), a broker ([ADR 0008](0008-messaging.md)), or the desktop and phone
host ([ADR 0010](0010-frontend.md#the-maui-host-in-the-apphost)). Versions come from
`Directory.Packages.props` ([ADR 0002](0002-package-management.md)).

#### Program.cs

PostgreSQL stands for the database the app chose; another one changes the first statement only.
Every resource comes from [Aspire Hosting](../building-blocks/aspire-hosting.md), so each app sets
up its database and monitoring the same way.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgresDatabase("postgres", "orders-db"); // Azure deployed; a container or a local instance run
var monitoring = builder.AddMonitoring("insights");            // workspace, caps and alerts deployed; the dashboard run

var migrations = builder
    .AddDotnetProject("orders-migrations", "../Company.Product.MigrationRunner/Company.Product.MigrationRunner.csproj")
    .WithReference(db).WaitFor(db);

var api = builder
    .AddDotnetProject("orders-api", "../../Orders/Company.Product.Orders.Api/Company.Product.Orders.Api.csproj")
    .WithReference(db).WaitForCompletion(migrations)
    .WithHealthCheck()
    .WithMonitoring(monitoring)
    .WithMcpServer("/mcp") // the app's MCP server (ADR 0016), found by local agents through the AppHost
    .WithCommand("reset-db", "Reset database", ResetDatabaseAsync);

builder.AddDotnetProject("app", "../../App/Company.Product.App.Web/Company.Product.App.Web.csproj")
    .WithReference(api).WaitFor(api)
    .WithBrowserLogs();

builder.Build().Run();
```

#### Rules

- Projects are added by path with `AddDotnetProject`; the Blazor web host too, with
  `.WithBrowserLogs()`. The MAUI host is
  [added its own way](0010-frontend.md#the-maui-host-in-the-apphost).
- Migrations run in `Company.Product.MigrationRunner`, a worker that applies every module's
  migrations and exits; each Api waits for its completion ([ADR 0005](0005-persistence.md)).
- A resource the package covers is added through it, never configured by hand in one app. What
  differs per machine or environment is an option in the AppHost's `AppDefaults` configuration
  section, such as `LocalDatabase: Instance` for a SQL Server on the developer's machine.
- Settings and secrets are Aspire parameters; nothing secret is committed.
- Routine development actions are resource commands (`WithCommand`), not scripts.
- The Api that hosts the app's MCP server ([ADR 0016](0016-setting-up-mcp.md)) declares it with
  `WithMcpServer`, so agents reach it through the AppHost.
- Resources Aspire cannot model are added through its customization hooks, never a second IaC
  tool; alert rules are modelled here too.
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- The E2E suite starts this host on its own ports per worktree, never a hard-coded one
  ([ADR 0014](0014-testing.md)).
- A resource added, renamed or removed changes its entry in the
  [container map](../building-blocks/c4-generator.md#the-container-map) in the same pull request.

### Further reading

- [Upgrade Aspire](https://aspire.dev/whats-new/upgrade-aspire/)
- [Options pattern](https://learn.microsoft.com/dotnet/core/extensions/options)
- [What's new in Aspire](https://aspire.dev/whats-new/)
