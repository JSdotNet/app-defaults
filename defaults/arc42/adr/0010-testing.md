---
title: "ADR 0010: Testing"
date: 2026-12-09
status: Accepted
tags: [testing, xunit, microsoft-testing-platform, nsubstitute, bogus, integration-tests, webapplicationfactory, testcontainers, e2e, playwright, aspire, architecture-tests, playwright-agents, azure-app-testing, test-pyramid, app-seam, red-first, evidence, testing-levels, adr, harness, fakes]
---
# ADR 0010: Testing

## Context

The guidance offered four testing profiles, Moq and NSubstitute side by side, and integration
tests that started the whole AppHost. Starting every resource for a test of one module is slow
and flaky, while mocking a database hides the bugs integration tests exist to find. End-to-end
tests that hard-code a port collide when two worktrees run at once. Nothing said which level
proves which claim, so requirements drifted towards slow end-to-end tests, coverage stood in
for proof, and the evidence a reviewer needed vanished with the worktree.

## Decision

**One test set per app**, all under the root `tests/` folder (ADR 0003): unit, architecture
and integration tests always, and E2E tests when the app has a UI.

**Every test proves one claim at the lowest level that shows it.** A claim is a requirement,
invariant, contract, structure rule or quality attribute the app's devbook writes down; a test
no claim names is not added. The levels, and how much each knows of the code (its box):

| Level | Box | Drives through | Proves |
|---|---|---|---|
| Static proof | white | The compiler, analyzers and architecture tests | Structure, boundaries, impossible states |
| Unit | white | A type's public methods | Invariants, rules over values |
| App seam | grey | A use case through its handler, its ports faked | Requirements and their scenarios |
| Integration | grey | HTTP through `WebApplicationFactory`, real dependencies in containers | Contracts, adapters, persistence, query counts |
| E2E | black | The UI, against the whole app under `aspire start` | The few journeys the app lives by, and the wiring |
| Exploratory | black | A person or the QA agent on a running environment | What nobody wrote down yet; a finding becomes a claim |

- **A requirement is proved at the app seam**: one test per scenario, named after it, in the
  module's unit test project. Integration proves it only when the claim is about a real
  adapter, a contract or a policy nobody triggers; a journey adds to it only for a flow the
  app would be broken without. When two levels could prove a claim, the lower one does.
- **Red first.** A new test is run and seen to fail before the change that makes it pass, and
  that failing run is kept as evidence.
- **Coverage is reported, never a gate.** Line coverage may be shown as a trend; no build
  fails on it.
- **Counts may gate, timings never.** A deterministic count (SQL statements per request,
  allocations, payload size) is asserted in the pull request build. Wall-clock time is
  measured nightly against a baseline and in production against an SLO; it opens an issue,
  never fails a merge.

**Unit and architecture tests.** xUnit v3 on Microsoft Testing Platform. NSubstitute for test
doubles and Bogus builders for test data; Moq is not used. `FakeTimeProvider` stands in for
time. Architecture tests enforce the module and slice boundaries of ADR 0003.

**Integration tests** host one module's Api in-process with `WebApplicationFactory`:

- Real dependencies (database, cache, broker) run in throwaway containers per test run.
- External services the app does not own are replaced by `Fake*` adapters; each also has a
  harness project the AppHost can start in its place for local runs.
- They never start the AppHost.

**E2E tests are the only tests that run through Aspire.** A Playwright (`@playwright/test`)
suite whose global setup:

1. runs `aspire start` detached and isolated, so each worktree gets its own ports;
2. reads the frontend URL Aspire assigned, never a hard-coded port;
3. after the run, fails on errors in `aspire otel logs` and in the browser logs each frontend
   sends through `.WithBrowserLogs()` (ADR 0002).

Devbook journeys reuse this suite rather than a second one.

**Watch, not adopted.** Two ways to run Playwright at scale are named but not defaults:

- *Playwright's healer agent* (`npx playwright init-agents`, with the planner and generator)
  repairs a failing test by rewriting it. A repair can hide a real regression, so it may only
  propose a change for review; it never runs unattended in CI, and its fix must still pass
  the Aspire log check above.
- *Azure App Testing* (Playwright Workspaces, the successor of Microsoft Playwright Testing)
  runs browsers in the cloud in parallel. The suite's apps run locally under `aspire start`,
  so remote browsers need the local endpoints exposed to them; it is worth adopting only
  when a suite outgrows one CI agent, and the app records that choice in its own ADR.

**Evidence is kept on the orphan branch `evidence/main`** and shown through the devbook
evidence procedures (`test-evidence`, `journey-run`, `proof`, `perf-evidence`,
`publish-evidence`, `pr-evidence`, `notify-evidence`). Devbook fixes each procedure's goal and
its output, a `manifest.json` listing every item with its claim, kind, path and outcome; the app
owns the recipe in `.agents/skills/<name>.md`, and app-defaults supplies
[variants](../../ai/procedures/evidence-recipes.md) for other runners and stores. The nightly build publishes to `evidence/main`, which keeps only the latest run;
nothing is committed to a code branch. A pull request's Evidence section, the notifications and
the devbook viewers read only the manifest.

**The app picks one of four testing levels** in `policy.testing.level` of `.devbook/config.json`;
the level decides which findings block, and below it they warn. Each builds on the one before:

| Level | Name | Adds |
|---|---|---|
| 1 | Foundation | The test set above on every pull request; boundaries and banned APIs fail the build. The default, warn only |
| 2 | Traceable | Every requirement and invariant links its proof at the expected level; linked tests ran and passed; the red run is recorded |
| 3 | Reviewable | Test names match their scenarios; key flows have journeys with screenshots; the C4 model matches the project references |
| 4 | Guarded | Every proof is shown to fail without its claim (`proof`), nightly journeys, budgets and benchmarks from arc42 chapter 10 |

### Test harness

Stand-ins for the external services an app calls but does not own: a payment provider, a
mail service, a partner API.

#### Two stand-ins per external service

| Stand-in | Where | Used by |
|---|---|---|
| `Fake{Service}` adapter | The integration test project, implementing the module's port | Integration tests, in-process |
| `Company.Product.Harness.{Service}` | `src/Harness/`, a small Api that speaks the service's protocol | The AppHost, for local runs and E2E tests |

```text
src/Harness/
└── Contoso.Orders.Harness.Payments/     # answers like the payment provider, from scripted cases
tests/Contoso.Orders.IntegrationTests/
└── Fakes/
    └── FakePaymentGateway.cs            # implements IPaymentGateway in memory
```

```csharp
// AppHost: in run mode the Api calls the harness instead of the real provider
if (builder.ExecutionContext.IsRunMode)
{
    var payments = builder.AddDotnetProject("payments-harness",
        "../../Harness/Contoso.Orders.Harness.Payments/Contoso.Orders.Harness.Payments.csproj");
    api.WithReference(payments);
}
```

#### Rules

- Real dependencies the app owns (its database, cache, broker) are never faked; integration
  tests run them in throwaway containers.
- Mocks (NSubstitute) are for unit tests only; integration tests use `Fake*` adapters.
- A fake records what it received, so a test asserts on the call, not on an internal.
- A harness is never deployed; the AppHost adds it only in run mode.
- A harness answers from scripted cases (success, decline, timeout) a test or person selects,
  so failure paths are reproducible.

## Consequences

### Positive

- Unit and integration tests stay fast and run without Aspire or a UI.
- Integration tests find real database and serialization bugs, not mock behaviour.
- E2E runs from parallel worktrees do not collide, and a server-side error fails the run even
  when the page looks fine.
- Requirements are proved fast at the app seam, so journeys stay few and a red run names the
  rule that broke.
- A reviewer reads test names, evidence and the trace of claims to proofs, not test bodies,
  and evidence outlives the worktree without weighing down the code history.

### Negative

- Integration tests need a container runtime on every developer machine and CI agent.
- Every external service needs a `Fake*` adapter and a harness project.
- E2E tests are slower and depend on the Aspire CLI and a browser install.
- Each evidence procedure the app adopts needs a recipe it maintains, and the nightly build
  needs push rights to `evidence/main`.
- A wall-clock regression is caught nightly or in production, after the merge that caused it.

## References

- [xUnit v3 with Microsoft Testing Platform](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)
- [Integration tests in ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests)
- [Playwright Test](https://playwright.dev/docs/intro)
- [Playwright test agents](https://playwright.dev/docs/test-agents)
- [Introducing Azure App Testing](https://techcommunity.microsoft.com/blog/appsonazureblog/introducing-azure-app-testing-scalable-end-to-end-app-validation/4440496)
- [Aspire CLI](https://aspire.dev/reference/cli/overview/)
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0003: Solution Structure

Replaces: none; new in this set.
