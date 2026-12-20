---
title: "ADR 0010: Testing"
date: 2026-12-20
status: Accepted
tags: [testing, xunit, microsoft-testing-platform, nsubstitute, nsubstitute-analyzers, bogus, bunit, component-tests, code-coverage, integration-tests, webapplicationfactory, testcontainers, e2e, playwright, microsoft-playwright, aspire, aspire-hosting-testing, distributedapplicationtestingbuilder, architecture-tests, azure-app-testing, test-pyramid, app-seam, red-first, evidence, testing-levels, adr, harness, fakes, proof-fact, rule-knockout, mutation-testing]
---
# ADR 0010: Testing

Every test proves one written claim at the lowest level that shows it, in one C# test set on xUnit v3.
Only end-to-end tests start the app through Aspire.

## Why

- Starting every resource for a test of one module is slow and flaky. Mocking a database hides the bugs
  an integration test exists to find.
- Requirements are proved fast at the app seam, so journeys stay few and a red run names the rule that
  broke.
- An E2E test that hard-codes a port collides when two worktrees run at once.
- A reviewer reads test names, evidence and the trace of claims to proofs, not test bodies, and the
  evidence outlives the worktree.

## Rejected

| Alternative | Why it lost |
|---|---|
| Moq | NSubstitute fills the same role, and one library is enough |
| Integration tests that start the whole AppHost | Slow and flaky for a test of one module |
| Mocked databases in integration tests | They hide mapping, query and migration bugs |
| Playwright Test in TypeScript | A second language and toolchain beside a Blazor app |
| Coverage as a gate | It counts lines that ran, not claims that are proved |
| Mutation testing | A knockout per rule answers the question that matters, without a second tool or a slow run |

## Consequences

- Knockout switches a whole rule off, so a wrong boundary passes it unless an edge-value test
  exists, and code outside the named rules has no such proof.
- Integration tests need a container runtime on every developer machine and CI agent.
- Every external service needs a `Fake*` adapter and a harness project.
- E2E tests are slower and need a browser install.
- The testing builder cannot replace a resource's injected services.
- Devbook's `scenario-derive` assumes Playwright Test, so an app writes its journey classes by hand.
- Each evidence procedure the app adopts needs a recipe it maintains, and the nightly build
  needs push rights to `evidence/main`.
- A wall-clock regression is caught nightly or in production, after the merge that caused it.

## How to apply

**One test set per app**, all under the root `tests/` folder (ADR 0003): unit, architecture
and integration tests always, and E2E tests when the app has a UI.

**Every test proves one claim at the lowest level that shows it.** A claim is a requirement,
invariant, contract, structure rule or quality attribute the app's devbook writes down; a test
no claim names is not added. The levels, and how much each knows of the code (its box):

| Level | Box | Drives through | Proves |
|---|---|---|---|
| Static proof | white | The compiler, analyzers and architecture tests | Structure, boundaries, impossible states |
| Unit | white | A type's public methods | Invariants, rules over values |
| Component | grey | One Blazor component rendered in memory by bUnit | What it shows per state, the events it raises, where a form shows an error |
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
  fails on it. `Microsoft.Testing.Extensions.CodeCoverage` collects it, the collector made for
  Microsoft Testing Platform.
- **Counts may gate, timings never.** A deterministic count (SQL statements per request,
  allocations, payload size) is asserted in the pull request build. Wall-clock time is
  measured nightly against a baseline and in production against an SLO; it opens an issue,
  never fails a merge.

**Unit and architecture tests.** xUnit v3 on Microsoft Testing Platform. NSubstitute for test
doubles and Bogus builders for test data; Moq is not used. `FakeTimeProvider` stands in for
time. `NSubstitute.Analyzers.CSharp` is referenced wherever NSubstitute is, so a wrong substitute
call fails the build. Architecture tests enforce the module and folder boundaries of ADR 0003.

**Component tests** render one Blazor component with bUnit, on the same runner and without a
browser or a running app. They are unit tests, in `Company.Product.App.Components.UnitTests`, and exist
only when the app has a UI (ADR 0009). Layout, styling, real JavaScript and whole journeys need a browser, so they stay in
the E2E suite.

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

**E2E tests are the only tests that run through Aspire**, in one C# suite per app: xUnit v3 on
`Microsoft.Playwright`. A shared xUnit fixture (`IAsyncLifetime`) builds the AppHost with
`DistributedApplicationTestingBuilder` from `Aspire.Hosting.Testing`. Playwright Test, the
TypeScript runner, is not used: the frontend is Blazor (ADR 0009), so the E2E tests share the
runner, language and CI step of every other test, with no Node toolchain or Aspire CLI to
install. The suite holds three guarantees:

1. **Own ports per worktree.** The testing builder randomizes ports by default.
2. **The URL Aspire assigned, never a hard-coded port.** The fixture waits for
   `app.ResourceNotifications.WaitForResourceHealthyAsync("frontend")` and reads
   `app.GetEndpoint("frontend")`.
3. **A server-side or browser error fails the run.** The fixture sets
   `Logging__Console__LogToStandardErrorThreshold=Error` on every resource, so an error reaches
   the test host as an Error entry rather than stdout, collects those entries through a logger
   registered with `builder.Services.AddLogging`, listens to each page's `Console` and
   `PageError` events, and fails the run on either.

The fixture starts the AppHost once per run, puts a timeout on every Aspire call, and disposes
it at the end, which removes its non-persistent containers; the dashboard stays off:

```csharp
public sealed class AppFixture : IAsyncLifetime
{
    DistributedApplication _app = null!;
    IPlaywright _playwright = null!;
    IBrowser _browser = null!;
    Uri _frontend = null!;
    readonly ErrorLog _errors = new();   // a thread-safe ILoggerProvider that keeps every Error entry
    public string RepoRoot { get; } = /* the worktree root */;

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Company_Product_AppHost>(timeout.Token);
        foreach (var resource in builder.Resources.OfType<IResourceWithEnvironment>().ToList())
            builder.CreateResourceBuilder(resource).WithEnvironment("Logging__Console__LogToStandardErrorThreshold", "Error");
        builder.Services.AddLogging(logging => logging.AddProvider(_errors));
        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("frontend", timeout.Token);
        _frontend = _app.GetEndpoint("frontend");
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async Task<IPage> NewPageAsync(string journey)
    {
        // Apply the setup fields of the journey at this address; throw on one the suite cannot set up.
        var page = await (await _browser.NewContextAsync(new() { BaseURL = _frontend.ToString() })).NewPageAsync();
        page.Console += (_, message) => { if (message.Type == "error") _errors.Add($"browser: {message.Text}"); };
        page.PageError += (_, error) => _errors.Add($"browser: {error}");
        return page;
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
        await _app.DisposeAsync();
        Assert.Empty(_errors.Entries);   // a server-side or browser error fails the run
    }
}
```

Register it with `[assembly: AssemblyFixture(typeof(AppFixture))]`. Devbook journeys reuse this
suite rather than a second one: devbook's xUnit `journey-run` seed takes `RepoRoot` and
`NewPageAsync` from the fixture.

**Watch, not adopted.** *Azure App Testing* (Playwright Workspaces, the successor of Microsoft
Playwright Testing) runs browsers in the cloud in parallel. The suite's apps run locally under
Aspire, so remote browsers need the local endpoints exposed to them; it is worth adopting only
when a suite outgrows one CI agent, and the app records that choice in its own ADR.

**Evidence is kept on the orphan branch `evidence/main`** and shown through the devbook
evidence procedures (`test-evidence`, `journey-run`, `proof`, `perf-evidence`,
`publish-evidence`, `pr-evidence`, `notify-evidence`). Devbook fixes each procedure's goal and
its output, a `manifest.json` listing every item with its claim, kind, path and outcome; the app
owns the recipe in `.agents/skills/<name>.md`. `devbook:init` and
`devbook:update` seed it, picking the xUnit variant of `journey-run` for this suite; only `proof`
replaces devbook's seed, with the
[recipe](../../../src/JSdotNet.Domain.Testing/proof-recipe.md) that ships in
`JSdotNet.Domain.Testing`. The nightly build publishes to `evidence/main`, which keeps only the
latest run; nothing is committed to a code branch. A pull request's Evidence section, the notifications and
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

### Further reading

- [xUnit v3 with Microsoft Testing Platform](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)
- [Integration tests in ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests)
- [Introducing Azure App Testing](https://techcommunity.microsoft.com/blog/appsonazureblog/introducing-azure-app-testing-scalable-end-to-end-app-validation/4440496)
- [Playwright for .NET](https://playwright.dev/dotnet/)
- [bUnit](https://bunit.dev/)
- [Code coverage on Microsoft Testing Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-code-coverage)
- [Aspire testing overview](https://aspire.dev/testing/overview/)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | E2E tests in C# only; bUnit component tests, the NSubstitute analyzers and the Microsoft coverage collector; devbook seeds the evidence recipes. | The frontend is Blazor, so the TypeScript suite had no case left, and a component state needs no browser. |
| 2026-12-17 | A `[ProofFact]` knockout test per domain rule. | Nothing showed that a test would notice a missing rule. |
| 2026-12-16 | An E2E suite in C# beside the TypeScript one. | A .NET-only test set needed no Node toolchain. |
| 2026-12-04 | One claim per test, testing levels, and evidence on `evidence/main`. | Nothing said which level proves which claim. |
| 2026-11-19 | One test set per app, and Aspire for E2E tests only. | Four testing profiles existed side by side. |
