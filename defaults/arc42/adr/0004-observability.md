---
title: "ADR 0004: Observability"
date: 2026-12-20
status: Accepted
tags: [observability, opentelemetry, logging, loggermessage, service-defaults, azure-monitor, application-insights, alerts, health-checks, aspire, adr]
---
# ADR 0004: Observability

Every service emits OpenTelemetry logs, traces and metrics through one ServiceDefaults project, and
every deployed app has Azure Monitor alert rules on them.

## Why

- Telemetry wired by hand in each service drifts apart and is easy to forget.
- Interpolated log messages allocate on every call and lose the structure that the dashboard and agents
  query.
- Telemetry without an alert shows what went wrong only after somebody looks.

## Rejected

| Alternative | Why it lost |
|---|---|
| Exporters configured per service | Each service drifts, and a new one starts without telemetry |
| A vendor SDK instead of OpenTelemetry | It ties application code to one backend |
| Interpolated log messages | No structure, and an allocation even when the level is off |
| Alert rules made in the portal | Nobody reviews them, and a new environment starts without them |

## Consequences

- `[LoggerMessage]` methods add a declaration per message.
- Alert limits need tuning per app before they stop raising false alarms.

## How to apply

- OpenTelemetry logs, traces and metrics are configured once in ServiceDefaults; services do
  not wire exporters themselves.
- The Aspire dashboard is the local backend; Azure Monitor (Application Insights) is the deployed
  one. The AppHost models it and passes its connection string (ADR 0002); ServiceDefaults adds
  the exporter only when that string is set.
- Log messages are `[LoggerMessage]` source-generated methods, never string interpolation.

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
| Use-case spans | Registers the `ActivitySource` of the [handler pipeline](../building-blocks/handler-pipeline.md#tracing) by name, `Company.Product.Handlers` |
| Health | `/health` (ready) and `/alive` (live) endpoints |
| Discovery | Service discovery for every `HttpClient` |
| Resilience | The standard handler on every `HttpClient` ([ADR 0018](0018-resilience.md)) |
| Failures | `ToProblem()`, the one mapping from a `Failure` to Problem Details ([Results](../building-blocks/results.md#from-errortype-to-a-status)) |

#### Rules

- Services never configure exporters, health endpoints or HTTP resilience themselves.
- Nothing domain-specific goes in this project; it references no module.

### Alerts

Telemetry nobody watches finds a failure only when a user reports it, so a deployed app has Azure Monitor
alert rules. The AppHost models them and `aspire deploy` applies them
([ADR 0002](0002-aspire-configuration-and-infrastructure.md)); none is made in the portal.

| Alert | Fires when |
|---|---|
| Availability | The `/health` endpoint of a service fails for several minutes |
| Failed requests | The share of 5xx responses passes its limit |
| Latency | The 95th percentile of request time passes its limit |
| Background work | A job keeps failing, or an [outbox](0019-messaging.md#outbox) row is given up |

- Every app starts with these four. It adds one only for a symptom a user would notice, never for a
  cause such as high CPU.
- The limits are the app's own. They come from the quality scenarios in its arc42 chapter `10`, whose
  `slo` names the alert.
- Every alert reaches one action group per environment and links to the query that shows the failure.
- An alert nobody acts on is changed or removed.

### Further reading

- [Aspire service defaults](https://aspire.dev/fundamentals/service-defaults/)
- [Compile-time logging source generation](https://learn.microsoft.com/dotnet/core/extensions/logger-message-generator)
- [Azure Monitor alerts](https://learn.microsoft.com/azure/azure-monitor/alerts/alerts-overview)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Azure Monitor is the deployed backend, and its alerts are part of observability; resilience moved to ADR 0018. | Telemetry nobody watches helps nobody, and resilience is a concern of its own. |
| 2026-11-19 | OpenTelemetry through ServiceDefaults, and source-generated logging. | Every service wired its own. |
