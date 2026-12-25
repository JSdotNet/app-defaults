---
title: "ADR 0013: Resilience"
date: 2026-12-25
status: Draft
tags: [resilience, polly, http, retries, circuit-breaker, service-defaults, fallacies-of-distributed-computing, outbox, inbox, idempotency, correlation, trace-context, adr]
---
# ADR 0013: Resilience

Every outgoing call is made resilient in its adapter: the standard HTTP resilience handler for HTTP, and
a Polly pipeline for anything else. Only a call that is safe to repeat is retried.

## Why

- Aspire's ServiceDefaults already adds the standard handler to every `HttpClient`, so each service gets
  the same behaviour without code of its own.
- The standard handler retries every HTTP method. A `POST` whose answer was lost is then sent again, and
  the write happens twice.
- A retry that sits above the adapter repeats more than the failed call, such as a whole command.

## Rejected

| Alternative | Why it lost |
|---|---|
| A retry loop in a handler or domain code | It repeats work that already succeeded, and hides the failure from the trace |
| A hand-built Polly pipeline per HTTP client | It repeats what the standard handler does, and drifts |
| Retrying writes by default, and switching it off per client | A forgotten client repeats writes without anyone noticing |

## Consequences

- A service that needs different HTTP resilience overrides the standard handler's options
  instead of composing its own.
- A write that fails on a passing fault reaches the caller as a failure, unless its client opted in.
- A client opts in only when the called operation is
  [idempotent](../08-crosscutting-concepts.md#idempotency), which someone has to check.

## How to apply

- HTTP clients use `AddStandardResilienceHandler()` from
  [ServiceDefaults](0012-observability.md#servicedefaults): timeouts, retries
  with jittered backoff and a circuit breaker. It retries [reads only](#what-is-retried).
- Polly v8 resilience pipelines are used only for non-HTTP adapters (a broker, cache or SDK
  client), configured in that adapter.
- Resilience stays at the adapter boundary; handlers and domain code have no retry loops.
- Nothing that retries runs inside a command's transaction
  ([ADR 0005](0005-persistence.md#inside-the-transaction)).

### What is retried

```csharp
// ServiceDefaults: reads are retried, writes are not
http.AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods());
```

| Call | Retried |
|---|---|
| `GET`, `HEAD`, `OPTIONS` | Yes |
| `POST`, `PUT`, `PATCH`, `DELETE` | No, unless the client opts in |
| A call refused with 401 or 403 | Never sent again unchanged. The adapter may renew an expired token and send it once more |

- **Opting in.** A client whose writes are idempotent, by an idempotency key or by nature, replaces the default
  handler where it is registered: `RemoveAllResilienceHandlers()`, then `AddStandardResilienceHandler()` with
  its own options. The first is marked experimental (EXTEXP0001), so the registration suppresses that
  diagnostic there and says why the write is safe to repeat.
- A write that times out may still have happened. The caller reads the current state before it tries again, or
  the write goes through the [outbox](0008-messaging.md#outbox).
- A `GET` that changes something is not safe to retry; it is a defect in the called Api.
- A client whose calls run longer than the standard 10 seconds an attempt sets its own timeouts in the same
  place, never none.

### Across the network

The [eight fallacies of distributed computing](https://en.wikipedia.org/wiki/Fallacies_of_distributed_computing)
are the assumptions a call between processes must not make. Each has its answer in these defaults:

| Fallacy | The answer |
|---|---|
| The network is reliable | Retries of [what is safe to repeat](#what-is-retried), with jittered backoff in the adapter, and the [outbox](0008-messaging.md#outbox) for what must happen after a commit |
| Latency is zero | A timeout on every call (the standard handler's attempt and total timeouts); no remote call inside a transaction |
| Bandwidth is infinite | A query projects only the columns its response holds ([ADR 0005](0005-persistence.md#read-side)); no payload in a log or span |
| The network is secure | TLS everywhere and a managed identity per service ([ADR 0011](0011-security.md)) |
| Topology doesn't change | Service discovery through Aspire; no address is hard-coded |
| There is one administrator | Every resource comes from the AppHost ([ADR 0003](0003-aspire-configuration-and-infrastructure.md)); nothing is set in a portal |
| Transport cost is zero | A module talks to another in process; a remote hop is a decision with its own ADR |
| The network is homogeneous | HTTP with Problem Details ([ADR 0009](0009-http-api.md)) and versioned integration events ([ADR 0008](0008-messaging.md)) |

**Delivery.** A call that must survive a crash goes through the
[outbox](0008-messaging.md#outbox): it is written in the command's own transaction and dispatched after the
commit, at least once, so its handler is idempotent. A message from outside the app is recognised as a
repeat by its idempotency key, the inbox side of the same guarantee
([Idempotency](../08-crosscutting-concepts.md#idempotency)). The outbox itself stays described in ADR 0008.

**Correlation.** One id follows a request across every hop: the W3C trace context, which OpenTelemetry
propagates over HTTP and the broker ([ADR 0012](0012-observability.md)). An outbox row keeps the trace id of
the command that wrote it, and the dispatcher's trace links back to it, so a durable handler that fails is
found from the request that caused it. No hand-rolled correlation header is added beside it.

### Further reading

- [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience)
