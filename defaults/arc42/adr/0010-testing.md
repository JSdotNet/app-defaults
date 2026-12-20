---
title: "ADR 0010: Testing"
date: 2026-12-20
status: Accepted
tags: [testing, xunit, microsoft-testing-platform, nsubstitute, bogus, integration-tests, webapplicationfactory, testcontainers, e2e, playwright, microsoft-playwright, aspire, aspire-hosting-testing, distributedapplicationtestingbuilder, architecture-tests, playwright-agents, azure-app-testing, test-pyramid, app-seam, red-first, evidence, testing-levels, adr, harness, fakes, proof-fact, rule-knockout, mutation-testing]
---
# ADR 0010: Testing

## Context

The guidance offered four testing profiles, Moq and NSubstitute side by side, and integration
tests that started the whole AppHost. Starting every resource for a test of one module is slow
and flaky, while mocking a database hides the bugs integration tests exist to find. End-to-end
tests that hard-code a port collide when two worktrees run at once, and a team that writes
every other test in C# had no E2E path without TypeScript. Nothing said which level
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
| App seam | grey | A use case through its handler, without the pipeline, its ports faked | Requirements and their scenarios |
| Integration | grey | HTTP through `WebApplicationFactory`, real dependencies in containers | Contracts, adapters, persistence, the [handler pipeline](../building-blocks/handler-pipeline.md), query counts |
| E2E | black | The UI, against the whole app started by Aspire | The few journeys the app lives by, and the wiring |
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
time. Architecture tests enforce the module and folder boundaries of ADR 0003.

**Rule proofs.** Every named domain rule has a `[ProofFact]` knockout test from
[`JSdotNet.Domain.Testing`](../../../src/JSdotNet.Domain.Testing/README.md), which must be PROVEN
in the ordinary unit test run ([08 Testing](../08-crosscutting-concepts.md#testing)). The package
extends xUnit v3, adding a fact its runner runs with the rule on and again with it off; it is not
a new test library. **Mutation testing is not adopted.** A knockout answers the question that
matters per rule, whether a test would notice its absence, without a second tool or a slow
separate run; the boundaries it cannot see get tests at their edge values.

**Integration tests** host one module's Api in-process with `WebApplicationFactory`:

- Real dependencies (database, cache, broker) run in throwaway containers per test run.
- External services the app does not own are replaced by `Fake*` adapters; each also has a
  harness project the AppHost can start in its place for local runs.
- They never start the AppHost.

**E2E tests are the only tests that run through Aspire**, in one suite per app, picked by the
language its E2E tests are written in:

| Suite | Choose when | Starts the app |
|---|---|---|
| Playwright Test (`@playwright/test`) | The E2E tests are written in TypeScript, as a JS/TS frontend's team does | A global setup runs `aspire start` detached and isolated |
| xUnit v3 on `Microsoft.Playwright` | The test set is .NET only, as for a Blazor frontend (ADR 0009) whose team writes no TypeScript | A shared xUnit fixture (`IAsyncLifetime`) builds the AppHost with `DistributedApplicationTestingBuilder` from `Aspire.Hosting.Testing` |

Both suites hold the same three guarantees:

1. **Own ports per worktree.** `aspire start` runs isolated; the testing builder randomizes
   ports by default.
2. **The URL Aspire assigned, never a hard-coded port.** The global setup reads it from
   `aspire start`; the fixture waits for `app.ResourceNotifications.WaitForResourceHealthyAsync("frontend")`
   and reads `app.GetEndpoint("frontend")`.
3. **A server-side or browser error fails the run.** Playwright Test checks `aspire otel logs`
   and the browser logs each frontend sends through `.WithBrowserLogs()` (ADR 0002). The
   fixture sets `Logging__Console__LogToStandardErrorThreshold=Error` on every resource, so
   an error reaches the test host as an Error entry rather than stdout, collects those
   entries through a logger registered with `builder.Services.AddLogging`, listens to each
   page's `Console` and `PageError` events, and fails the run on either.

The testing builder is chosen for a .NET-only test set because the E2E tests then share the
runner, language and CI step of every other test, with no Node toolchain or Aspire CLI to
install. Playwright Test stays the choice for tests written in TypeScript: they share the
frontend team's language, and devbook's scenario tools read its spec headers. The fixture
starts the AppHost once per run, puts a timeout on every Aspire call, and disposes it at the
end, which removes its non-persistent containers; the dashboard stays off. Devbook journeys
reuse the app's suite rather than a second one; the xUnit suite's recipe is
[journey-run-xunit-playwright](../../ai/procedures/journey-run-xunit-playwright.md).

**Watch, not adopted.** Two ways to run Playwright at scale are named but not defaults:

- *Playwright's healer agent* (`npx playwright init-agents`, with the planner and generator)
  repairs a failing test by rewriting it. A repair can hide a real regression, so it may only
  propose a change for review; it never runs unattended in CI, and its fix must still pass
  the Aspire log check above.
- *Azure App Testing* (Playwright Workspaces, the successor of Microsoft Playwright Testing)
  runs browsers in the cloud in parallel. The suite's apps run locally under Aspire,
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
└── Company.Product.Harness.Payments/     # answers like the payment provider, from scripted cases
tests/Company.Product.Orders.IntegrationTests/
└── Fakes/
    └── FakePaymentGateway.cs            # implements IPaymentGateway in memory
```

```csharp
// AppHost: in run mode the Api calls the harness instead of the real provider
if (builder.ExecutionContext.IsRunMode)
{
    var payments = builder.AddDotnetProject("payments-harness",
        "../../Harness/Company.Product.Harness.Payments/Company.Product.Harness.Payments.csproj");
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
- A .NET-only team writes its E2E tests in C# on the same runner as every other test.
- A domain rule no test depends on fails the build, in the same run as every other unit test.
- Requirements are proved fast at the app seam, so journeys stay few and a red run names the
  rule that broke.
- A reviewer reads test names, evidence and the trace of claims to proofs, not test bodies,
  and evidence outlives the worktree without weighing down the code history.

### Negative

- Knockout switches a whole rule off, so a wrong boundary passes it unless an edge-value test
  exists, and code outside the named rules has no such proof.
- Integration tests need a container runtime on every developer machine and CI agent.
- Every external service needs a `Fake*` adapter and a harness project.
- E2E tests are slower and need a browser install; the Playwright Test suite also needs Node
  and the Aspire CLI.
- Two E2E suites are offered. Devbook's scenario tools do not read the xUnit suite, and the
  testing builder cannot replace a resource's injected services.
- Each evidence procedure the app adopts needs a recipe it maintains, and the nightly build
  needs push rights to `evidence/main`.
- A wall-clock regression is caught nightly or in production, after the merge that caused it.

## References

- [xUnit v3 with Microsoft Testing Platform](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)
- [Integration tests in ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests)
- [Playwright Test](https://playwright.dev/docs/intro)
- [Playwright test agents](https://playwright.dev/docs/test-agents)
- [Introducing Azure App Testing](https://techcommunity.microsoft.com/blog/appsonazureblog/introducing-azure-app-testing-scalable-end-to-end-app-validation/4440496)
- [Playwright for .NET](https://playwright.dev/dotnet/)
- [Aspire testing overview](https://aspire.dev/testing/overview/)
- [Aspire CLI](https://aspire.dev/reference/cli/overview/)
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0003: Solution Structure
