---
title: "ADR 0004: Observability and Resilience"
date: 2026-12-20
status: Accepted
tags: [observability, opentelemetry, logging, loggermessage, service-defaults, resilience, polly, http, adr, aspire, health-checks, azure-monitor, application-insights]
---
# ADR 0004: Observability and Resilience

## Context

Telemetry and resilience wired by hand in each service drift apart and are easy to forget.
Aspire's ServiceDefaults project already configures OpenTelemetry and the standard HTTP
resilience handler for every service that calls `AddServiceDefaults()`. Interpolated log
messages allocate on every call and lose their structure.

## Decision

**Observability.**

- OpenTelemetry logs, traces and metrics are configured once in ServiceDefaults; services do
  not wire exporters themselves.
- The Aspire dashboard is the local backend; Azure Monitor (Application Insights) is the deployed
  one. The AppHost models it and passes its connection string (ADR 0002); ServiceDefaults adds
  the exporter only when that string is set.
- Log messages are `[LoggerMessage]` source-generated methods, never string interpolation.

**Resilience.**

- HTTP clients use `AddStandardResilienceHandler()` from ServiceDefaults: timeouts, retries
  with jittered backoff and a circuit breaker.
- Polly v8 resilience pipelines are used only for non-HTTP adapters (a broker, cache or SDK
  client), configured in that adapter.
- Resilience stays at the adapter boundary; handlers and domain code have no retry loops.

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
| Resilience | `AddStandardResilienceHandler()` on every `HttpClient`: timeout, jittered retry, circuit breaker |
| Failures | `ToProblem()`, the one mapping from a `Failure` to Problem Details ([Results](../building-blocks/results.md#from-errortype-to-a-status)) |

#### Rules

- Services never configure exporters, health endpoints or HTTP resilience themselves.
- Polly v8 pipelines for non-HTTP adapters live in that adapter, not here.
- Nothing domain-specific goes in this project; it references no module.

## Consequences

### Positive

- Every service emits the same telemetry and gets the same HTTP resilience with no per-service
  code.
- Structured, allocation-free logging that the dashboard and agents can query.

### Negative

- A service that needs different HTTP resilience overrides the standard handler's options
  instead of composing its own.
- `[LoggerMessage]` methods add a declaration per message.

## References

- [Aspire service defaults](https://aspire.dev/fundamentals/service-defaults/)
- [Compile-time logging source generation](https://learn.microsoft.com/dotnet/core/extensions/logger-message-generator)
- [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience)
- ADR 0002: Aspire, Configuration and Infrastructure
