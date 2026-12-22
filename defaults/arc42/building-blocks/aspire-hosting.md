---
title: "Building Block: Aspire Hosting"
date: 2026-12-23
status: Accepted
tags: [building-blocks, aspire, apphost, hosting-integration, jsdotnet-aspire-hosting, health-checks, sql-server, postgresql, azure-sql, application-insights, alerts, azure-monitor, options]
---
# Building Block: Aspire Hosting

`JSdotNet.Aspire.Hosting`: the Aspire hosting integration that holds the team's hosting choices, so
every app that uses a resource sets it up the same way: the same database servers, the same Application
Insights with the same caps and alerts. What differs per machine or environment is an option, not code. Part of the
[building-block view](../05-building-block-view.md); the source is
[JSdotNet.Aspire.Hosting](https://github.com/JSdotNet/app-defaults/blob/main/aspire/integrations/JSdotNet.Aspire.Hosting/README.md).

## Interfaces

| Member | Does |
|---|---|
| `AddSqlServerDatabase(server, database)` | A database, its server created once per name and shared by its databases: on Azure SQL when deployed; under `aspire run` a SQL Server container with a data volume and a persistent lifetime, or the local instance in `ConnectionStrings:{database}` |
| `AddPostgresDatabase(server, database)` | The same on Azure Database for PostgreSQL flexible server |
| `AddMonitoring(name)` | When deployed: a Log Analytics workspace with its retention and daily cap, Application Insights on it, and `AddAlerts`. Under `aspire run`: nothing, the dashboard shows the telemetry |
| `WithMonitoring(monitoring)` | Sends a project's telemetry to that Application Insights, when there is one |
| `WithHealthCheck()` | Marks a project healthy only when its `/health` endpoint answers |
| `AppDefaultsResourceExtensions.HealthPath` | `/health`, the path ServiceDefaults maps in every service |
| `AddAlerts(name, insights)` | The default alert rules of [ADR 0012](../adr/0012-observability.md#alerts) over Application Insights, an action group, and a Logic App relay to GitHub; adds the parameters `{name}-github-repository` and the secret `{name}-github-token` |
| `WithAlertLimit(limit, parameter)` | Sets the failed-request share, the exception count or the p95 latency from an Aspire parameter |
| `WithHealthChecks(urls)` | A standard availability test per public `/health` URL |

The members live in the `Aspire.Hosting` namespace, so an AppHost needs no extra `using`.

## Options

Every method reads `AppDefaultsHostingOptions` from the AppHost's `AppDefaults` configuration section, and
takes an `Action<AppDefaultsHostingOptions>` that overrides it in code. The defaults are the team's choices: an AppHost with no `AppDefaults` section gets all of them, and a
section that sets one option keeps the default for the rest.

| Option | Default | Set it when |
|---|---|---|
| `LocalDatabase` | `Container` | A developer runs SQL Server or PostgreSQL on the machine: `Instance`, with the connection string in user secrets |
| `Monitoring:ProvisionWhenRunning` | `false` | A local run must send telemetry to Azure |
| `Monitoring:RetentionDays`, `Monitoring:DailyCapGb` | 30, 1 | Per environment, in `appsettings.{Environment}.json` |
| `Monitoring:FailedRequestPercent`, `ExceptionCount`, `P95LatencyMs` | 5, 10, 1000 | Per environment |
| `Monitoring:HealthUrls` | none | The public `/health` URL of each deployed service, for Availability |

```json
// The AppHost's user secrets on a machine with SQL Server Developer Edition
{ "AppDefaults": { "LocalDatabase": "Instance" },
  "ConnectionStrings": { "orders-db": "Server=.;Database=orders;Trusted_Connection=True;TrustServerCertificate=True" } }
```

## Integration

- The [AppHost](../adr/0003-aspire-configuration-and-infrastructure.md#apphost) references the package
  and adds its database and projects through these members.
- `aspire new` with the team's config source puts the package in a new app, and `aspire add
  JSdotNet.Aspire.Hosting` adds it to an existing one
  ([the config source's README](https://github.com/JSdotNet/app-defaults/blob/main/aspire/README.md)).
- `WithHealthCheck` relies on the `/health` endpoint
  [ServiceDefaults](../adr/0012-observability.md#servicedefaults) maps; `WaitFor` on such a project
  waits until the service is ready, not only started.
- A default the whole team needs goes in this package, not in a per-solution `Aspire.Extensions`
  project.

## Dependencies

| Direction | What | Through |
|---|---|---|
| Uses it | `Company.Product.AppHost` | The `Add*` and `With*` members |
| It needs | `Aspire.Hosting`, `Aspire.Hosting.Azure`, `Aspire.Hosting.Azure.Sql`, `Aspire.Hosting.Azure.PostgreSQL`, `Aspire.Hosting.Azure.ApplicationInsights`, `Aspire.Hosting.Azure.OperationalInsights` | The resources it configures |
| It needs | ServiceDefaults in every service | The `/health` endpoint it checks |
