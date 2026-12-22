---
title: "Building Block: Aspire Hosting"
date: 2026-12-20
status: Accepted
tags: [building-blocks, aspire, apphost, hosting-integration, jsdotnet-appdefaults-hosting, health-checks, sql-server, postgresql]
---
# Building Block: Aspire Hosting

`JSdotNet.AppDefaults.Hosting`: the Aspire hosting integration with the resource definitions every
AppHost shares, so an app writes each default once instead of per resource. Part of the
[building-block view](../05-building-block-view.md); the source is
[JSdotNet.AppDefaults.Hosting](https://github.com/JSdotNet/app-defaults/blob/main/aspire/integrations/JSdotNet.AppDefaults.Hosting/README.md).

## Interfaces

| Member | Does |
|---|---|
| `AddDefaultsSqlServer(name)` | Adds SQL Server with a data volume and a persistent lifetime, so a restart keeps the local database |
| `AddDefaultsPostgres(name)` | The same for PostgreSQL |
| `WithDefaultsHealthCheck()` | Marks a project healthy only when its `/health` endpoint answers |
| `AppDefaultsResourceExtensions.HealthPath` | `/health`, the path ServiceDefaults maps in every service |

The members live in the `Aspire.Hosting` namespace, so an AppHost needs no extra `using`.

## Integration

- The [AppHost](../adr/0004-aspire-configuration-and-infrastructure.md#apphost) references the package
  and adds its database and projects through these members.
- `aspire new` with the team's config source puts the package in a new app, and `aspire add
  JSdotNet.AppDefaults.Hosting` adds it to an existing one
  ([the config source's README](https://github.com/JSdotNet/app-defaults/blob/main/aspire/README.md)).
- `WithDefaultsHealthCheck` relies on the `/health` endpoint
  [ServiceDefaults](../adr/0012-observability.md#servicedefaults) maps; `WaitFor` on such a project
  waits until the service is ready, not only started.
- A default the whole team needs goes in this package, not in a per-solution `Aspire.Extensions`
  project.

## Dependencies

| Direction | What | Through |
|---|---|---|
| Uses it | `Company.Product.AppHost` | The `AddDefaults*` and `WithDefaults*` members |
| It needs | `Aspire.Hosting`, `Aspire.Hosting.SqlServer`, `Aspire.Hosting.PostgreSQL` | The resources it configures |
| It needs | ServiceDefaults in every service | The `/health` endpoint it checks |
