---
title: "ADR 0018: Resilience"
date: 2026-12-20
status: Accepted
tags: [resilience, polly, http, retries, circuit-breaker, service-defaults, adr]
---
# ADR 0018: Resilience

Every outgoing call is made resilient in its adapter: the standard HTTP resilience handler for HTTP, and
a Polly pipeline for anything else.

## Why

- Aspire's ServiceDefaults already adds the standard handler to every `HttpClient`, so each service gets
  the same behaviour without code of its own.
- A retry that sits above the adapter repeats more than the failed call, such as a whole command.

## Rejected

| Alternative | Why it lost |
|---|---|
| A retry loop in a handler or domain code | It repeats work that already succeeded, and hides the failure from the trace |
| A hand-built Polly pipeline per HTTP client | It repeats what the standard handler does, and drifts |

## Consequences

- A service that needs different HTTP resilience overrides the standard handler's options
  instead of composing its own.
- A retry can repeat a write, so the called operation has to be
  [idempotent](../08-crosscutting-concepts.md#idempotency).

## How to apply

- HTTP clients use `AddStandardResilienceHandler()` from
  [ServiceDefaults](0004-observability.md#servicedefaults): timeouts, retries
  with jittered backoff and a circuit breaker.
- Polly v8 resilience pipelines are used only for non-HTTP adapters (a broker, cache or SDK
  client), configured in that adapter.
- Resilience stays at the adapter boundary; handlers and domain code have no retry loops.
- Nothing that retries runs inside a command's transaction
  ([ADR 0005](0005-persistence.md#inside-the-transaction)).

### Further reading

- [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Split from ADR 0004; the choice is unchanged. | Observability and resilience are two concerns. |
| 2026-11-19 | The standard resilience handler, and Polly only for non-HTTP adapters. | Every service wired its own. |
