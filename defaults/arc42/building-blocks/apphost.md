---
title: "Building Block: AppHost"
date: 2026-12-06
status: Accepted
tags: [building-blocks, aspire, apphost, orchestration, deployment, structure, c4, aspire-map]
---
# Building Block: AppHost

`Company.Product.AppHost` is the one model of every resource the app needs, from `aspire run`
on a laptop to `aspire deploy` in Azure (ADR 0002). Part of the
[building-block view](../05-building-block-view.md).

## Project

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

## Program.cs

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("postgres").AddDatabase("orders-db");

var migrations = builder
    .AddDotnetProject("orders-migrations", "../Contoso.Orders.MigrationRunner/Contoso.Orders.MigrationRunner.csproj")
    .WithReference(db).WaitFor(db);

var api = builder
    .AddDotnetProject("orders-api", "../../Orders/Contoso.Orders.Api/Contoso.Orders.Api.csproj")
    .WithReference(db).WaitForCompletion(migrations)
    .WithCommand("reset-db", "Reset database", ResetDatabaseAsync);

builder.AddDotnetProject("app", "../../App/Contoso.Orders.App.Web/Contoso.Orders.App.Web.csproj")
    .WithReference(api).WaitFor(api)
    .WithBrowserLogs();

// Only when the app ships to desktop or phone (ADR 0009).
var tunnel = builder.AddDevTunnel("app-tunnel")
    .WithAnonymousAccess()
    .WithReference(api.GetEndpoint("https"));

var maui = builder.AddMauiProject("app-maui", "../../App/Contoso.Orders.App.Maui/Contoso.Orders.App.Maui.csproj");
maui.AddWindowsDevice().WithReference(api);
maui.AddAndroidEmulator().WithOtlpDevTunnel().WithReference(api, tunnel);

builder.Build().Run();
```

## The container map

`.devbook/arc42/c4/aspire-map.json` maps each resource to the C4 container it is, and is the
only hand-written input of the generated container level (ADR 0014). Resources sharing an
`element` fold into one container; `drop` leaves resources out of the view.

```json
{
  "drop": ["*-browser-logs"],
  "resources": {
    "orders-api":        { "element": "orders.api", "name": "Contoso.Orders.Api", "description": "HTTP edge of the Orders module.", "technology": "ASP.NET Core Minimal APIs" },
    "orders-migrations": { "element": "orders.migrations", "name": "MigrationRunner", "description": "Applies every module's migrations, then exits.", "technology": ".NET worker" },
    "postgres":          { "element": "orders.db", "name": "orders-db", "description": "The Orders module's schema, outbox and notifications.", "technology": "PostgreSQL" },
    "orders-db":         { "element": "orders.db" },
    "orders-files":      { "element": "orders.files", "name": "orders-files", "description": "File bytes behind IFileStorage.", "technology": "Azure Blob Storage" },
    "app":               { "element": "orders.app", "name": "App", "description": "The web UI under src/App/.", "technology": "Blazor Web App" },
    "app-maui":          { "element": "orders.app-maui", "name": "App.Maui", "description": "The desktop and phone UI under src/App/.", "technology": ".NET MAUI Blazor Hybrid" }
  }
}
```

## Rules

- Projects are added by path with `AddDotnetProject`; the Blazor web host too, with
  `.WithBrowserLogs()`. The MAUI host is added with `AddMauiProject` and one device per target
  platform, never a `ProjectReference`; iOS and Android reach the API through a dev tunnel
  (ADR 0009).
- Migrations run in `Company.Product.MigrationRunner`, a worker that applies every module's
  migrations and exits; each Api waits for its completion (ADR 0006).
- Settings and secrets are Aspire parameters; nothing secret is committed.
- Routine development actions are resource commands (`WithCommand`), not scripts.
- A [harness](test-harness.md) service can be started in place of an external one for local
  runs.
- Resources Aspire cannot model are added through its customization hooks, never a second IaC
  tool; alert rules are modelled here too.
- Hot reload uses `dotnet watch` until `aspire run --watch` supports `AddDotnetProject`.
- The E2E suite starts this host with `aspire start`, detached and isolated (ADR 0010).
- A resource added, renamed or removed changes `aspire-map.json` in the same pull request
  (ADR 0014).
