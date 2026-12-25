---
title: "ADR 0012: Observability"
date: 2026-12-25
status: Accepted
tags: [observability, opentelemetry, logging, loggermessage, service-defaults, azure-monitor, application-insights, alerts, health-checks, aspire, adr, imetrics, meter-factory, custom-metrics]
---
# ADR 0012: Observability

Every service emits OpenTelemetry logs, traces and metrics through one ServiceDefaults project, every
use case is traced and logged by the handler pipeline, and every deployed app has Azure Monitor alert
rules, deployed with it, that open a GitHub issue.

## Why

- Telemetry wired by hand in each service drifts apart and is easy to forget.
- Interpolated log messages allocate on every call and lose the structure that the dashboard and agents
  query.
- Telemetry without an alert shows what went wrong only after somebody looks, and an alert that only
  sends a mail is forgotten; an issue is tracked like any other work.
- Application Insights drops telemetry above its limits, so an app that does not plan for them loses
  data exactly when it is busiest.

## Rejected

| Alternative | Why it lost |
|---|---|
| Exporters configured per service | Each service drifts, and a new one starts without telemetry |
| A vendor SDK instead of OpenTelemetry | It ties application code to one backend |
| Interpolated log messages | No structure, and an allocation even when the level is off |
| Alert rules made in the portal | Nobody reviews them, and a new environment starts without them |
| Log statements in every handler | The pipeline already records each use case once, in the same shape |
| No sampling | Ingestion and cost grow with traffic until throttling or the daily cap drops data |

## Consequences

- Feature code logs little: a use case's span and its refusal log come from the
  [handler pipeline](../building-blocks/handler-pipeline.md#tracing). What it does log is a
  `[LoggerMessage]` declaration per message.
- The analyzers that hold this rule do not see a Razor component's `@code` block, so a test covers it.
- Sampled traces are incomplete by design, so alerts read metrics, which are never sampled.
- Alert limits need tuning per app before they stop raising false alarms.
- The GitHub relay is one more resource per environment, with a token to rotate.

## How to apply

- OpenTelemetry logs, traces and metrics are configured once in ServiceDefaults; services do
  not wire exporters themselves.
- The Aspire dashboard is the local backend; Azure Monitor (Application Insights) is the deployed
  one. The AppHost models it and passes its connection string (ADR 0003); ServiceDefaults adds
  the exporter only when that string is set.
- Every use case gets its span, its log scope and its refusal log from the
  [tracing decorator](../building-blocks/handler-pipeline.md#tracing) of the handler pipeline. A
  handler does not log its own start, end or failure.
- What feature code logs beyond that, such as a step inside an adapter, is a `[LoggerMessage]`
  source-generated method. The build [enforces it](#enforcing-loggermessage).

### Enforcing LoggerMessage

Two analyzers are warnings in the root `.editorconfig`, and so errors in every build
([ADR 0001](0001-platform-and-build.md)):

| Rule | Refuses |
|---|---|
| CA1848 | A call to an `ILogger` extension method such as `LogWarning` |
| CA2254 | A message template that is not a constant |

- .NET has CA1848 off and CA2254 at suggestion, so an app without these two lines gets no error.
- Analyzers skip generated code, so neither reports a call in a Razor component's `@code` block. An
  architecture test scans the `.razor` files for `ILogger` extension calls.
- A component declares its `[LoggerMessage]` methods in its `.razor.cs` file, because the logging generator
  cannot see the code the Razor generator writes.
- A level chosen at run time is a `LogLevel` parameter on a method whose attribute names no level.
- Tests may call the extension methods.

### ServiceDefaults

`Company.Product.ServiceDefaults` is the one place every service gets its telemetry, health
checks, service discovery and HTTP resilience.

#### Use

```csharp
builder.AddServiceDefaults();   // in every service's Program.cs
app.MapDefaultEndpoints();      // /health and /alive
```

#### What it wires

| Concern | Default |
|---|---|
| Telemetry | OpenTelemetry logs, traces and metrics; OTLP to the Aspire dashboard locally, Azure Monitor when deployed, each switched on by the AppHost |
| Module signals | Registers every module's `ActivitySource` and `Meter` by name |
| Metrics classes | `IMetrics` and `AddMetrics<T>()`, below |
| Use-case spans | Registers the `ActivitySource` of the [handler pipeline](../building-blocks/handler-pipeline.md#tracing) by name, `JSdotNet.Handlers`, and the outbox dispatcher's, `JSdotNet.UnitOfWork`, also as a meter for `OutboxMetrics` |
| Health | `/health` (ready) and `/alive` (live) endpoints; the AppHost waits on `/health` through `WithHealthCheck` ([Aspire Hosting](../building-blocks/aspire-hosting.md)) |
| Discovery | Service discovery for every `HttpClient` |
| Resilience | The standard handler on every `HttpClient` ([ADR 0013](0013-resilience.md)) |
| Failures | `ToProblem()`, the one mapping from a `Failure` to Problem Details ([Results](../building-blocks/results.md#from-errortype-to-a-status)) |

#### Rules

- Services never configure exporters, health endpoints or HTTP resilience themselves.
- Nothing domain-specific goes in this project; it references no module.

### Metrics

A module's own measurements sit in one metrics class per area, never in the code that measures:

```csharp
// Company.Product.Identity/Sessions/SessionMetrics.cs
public sealed class SessionMetrics : IMetrics
{
    public const string MeterName = "Company.Product.Identity.Sessions";

    private readonly Counter<long> _signedIn;

    public SessionMetrics(IMeterFactory meters, IServiceScopeFactory scopes)
    {
        var meter = meters.Create(MeterName);
        _signedIn = meter.CreateCounter<long>("identity.sessions.signed_in", description: "Sign-ins");
        meter.CreateObservableGauge("identity.sessions.active", () => ActiveSessions(scopes),
            description: "Sessions not yet ended");   // read on each collection, in a scope of its own
    }

    public void SignedIn(string method) => _signedIn.Add(1, new KeyValuePair<string, object?>("method", method));
}

builder.Services.AddMetrics<SessionMetrics>();   // in AddIdentityModule
```

- The class creates its `Meter` from `IMeterFactory` and every instrument once, in its constructor; a
  caller injects it and calls a method named for what happened, never an instrument.
- `MeterName` starts with `Company.Product`, so ServiceDefaults exports it with no registration of its
  own; an instrument is named `{module}.{area}.{measure}`, lowercase with dots.
- `AddMetrics<T>()` registers the class as a singleton and creates it when the host starts, so an
  observable instrument reports from the first collection, before anything injects it.
- An observable instrument opens its own scope for what it reads; it never holds a scoped service.
- The packages follow the same pattern: `OutboxMetrics` in `JSdotNet.UnitOfWork` measures the outbox
  ([Unit of Work and Outbox](../building-blocks/unit-of-work-and-outbox.md#durable-event-handlers)).
- A count that alerts or a dashboard reads is a metric, never a log line counted by a query: metrics are
  never sampled.

### Limits

Application Insights has [service limits](https://learn.microsoft.com/azure/azure-monitor/fundamentals/service-limits#application-insights)
that drop telemetry without an error in the app: a daily cap per resource and workspace, throttling
per second, a maximum item size, and truncated messages and property values. The app plans for them:

| Limit | The default |
|---|---|
| Volume | Traces are sampled at the source by the Azure Monitor exporter, rate-limited per environment; metrics are never sampled, and logs follow the sampling of their trace |
| Daily cap | **The cost guard.** `AddMonitoring` sets the same daily cap on Application Insights and on its Log Analytics workspace, per environment, above the normal volume, so a flood of telemetry stops ingesting instead of running up the bill. A cap reached is an alert, because the rest of that day is blind |
| Logs | `Information` and up in production; `Debug` is never exported from a deployed app |
| Item size | No request or response body and no large payload in a log or span attribute; an id points to it |
| Retention | Set on the workspace per environment; what must outlive it is exported, not kept by raising it |

The caps and the retention are options in the AppHost's per-environment configuration and the sampling
rate an Aspire parameter, so each environment sets its own and a change is reviewed like code.

### Alerts

Telemetry nobody watches finds a failure only when a user reports it, so a deployed app has Azure Monitor
alert rules. They are infrastructure code in the AppHost and `aspire deploy` applies them
([ADR 0003](0003-aspire-configuration-and-infrastructure.md)); none is made in the portal.

| Alert | Fires when |
|---|---|
| Availability | The `/health` endpoint of a service fails for several minutes |
| Failed requests | The share of 5xx responses passes its limit |
| Exceptions | An exception type appears that the last week did not have, or the exception count passes its limit |
| Latency | The 95th percentile of request time passes its limit |
| Background work | A job keeps failing, or an [outbox](0008-messaging.md#outbox) row is given up |
| Telemetry | The daily cap is reached, or ingestion is throttled |

- The app starts with these six. It adds one only for a symptom a user would notice, never for a
  cause such as high CPU.
- The limits are the app's own. They come from the quality scenarios in its arc42 chapter `10`, whose
  `slo` names the alert.
- An alert nobody acts on is changed or removed.

#### Alert rules in the AppHost

Application Insights, its workspace with the cap and retention, and the alert rules come from one call to
the team's [Aspire Hosting](../building-blocks/aspire-hosting.md) integration, so every app has the same
monitoring and writes no Bicep:

```csharp
var monitoring = builder.AddMonitoring("insights"); // parameters insights-alerts-github-repository and -github-token

api.WithMonitoring(monitoring);
```

```json
// appsettings.Production.json of the AppHost: the limits of this environment
{ "AppDefaults": { "Monitoring": { "DailyCapGb": 5, "RetentionDays": 90, "P95LatencyMs": 800,
  "HealthUrls": [ "https://orders.contoso.com/health" ] } } }
```

The package ships the metric and log search rules above as Bicep, with one action group and a Logic App
that relays the alert to GitHub. Azure.Provisioning has no types for alert rules yet; when it has, the
package builds them in C# instead and the call stays the same. A limit left unset keeps the package's
default (30 days, 1 GB a day, 5 percent failed, 10 exceptions, 1000 ms). Under `aspire run` the call adds
nothing and the dashboard shows the telemetry. The package covers the
exception count; an exception type the last week did not have is a rule the app adds itself.

#### From an alert to a GitHub issue

```mermaid
flowchart LR
    Rule["Alert rule"] --> Group["Action group"] -->|"webhook, common alert schema"| Relay["Logic App relay"]
    Relay -->|"repository_dispatch"| Workflow["GitHub workflow"] --> Issue["Issue: one per alert rule"]
```

- An action group's webhook cannot carry a GitHub token, so the Logic App in the same Bicep receives the
  alert in the common alert schema and calls `repository_dispatch`, of type `azure-alert`, with a token kept as an Aspire secret.
- The workflow it starts opens one issue per alert rule and environment, labelled `alert`, with the
  alert's query link. A rule that fires again comments on its open issue instead of opening another;
  a resolved alert comments that it resolved.
- The issue is the record: who acts, what was found, what changed. Closing it after a fix that changes
  the limit or the rule is part of the fix.

### Further reading

- [Aspire service defaults](https://aspire.dev/fundamentals/service-defaults/)
- [Compile-time logging source generation](https://learn.microsoft.com/dotnet/core/extensions/logger-message-generator)
- [Azure Monitor alerts](https://learn.microsoft.com/azure/azure-monitor/alerts/alerts-overview)
- [Sampling with OpenTelemetry](https://learn.microsoft.com/azure/azure-monitor/app/opentelemetry-sampling)
- [Daily cap](https://learn.microsoft.com/azure/azure-monitor/logs/daily-cap)
