---
name: journey-run
description: "Walk this repository's journeys through its e2e suite and record, per journey, each part's outcome and each screenshot label's PNG in run.json beside its scenarios file — and return them as evidence manifest items. Use when: devbook:scenario-run runs journeys, proving a journey, refreshing a stale run or missing screenshots, 'run the journeys'."
goal: "Walk each journey and record its parts, outcomes and shots: for every journey the run covered whole, write run.json version 3 — exactly as .devbook/_tools/scenarios/README.md under The run fixes it — and one PNG per shot: label into the journey's run folder beside its scenarios file, writing nothing for a filtered run or one that executed none of its parts; and return one evidence manifest item of kind journey per run.json written and one of kind screenshot per PNG it took, each claiming the journey's address, in the version 1 shape devbook's evidence-manifest.schema.json fixes."
title: "journey-run Recipe: xUnit with Microsoft.Playwright"
date: 2026-12-16
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, journey-run, xunit, playwright, e2e, aspire, aspire-hosting-testing]
---
# Journey Run: xUnit with Microsoft.Playwright

Walk the journeys through an xUnit v3 suite on `Microsoft.Playwright` and write what each part
did. **Edit this file** — the suite, its runner, and how a journey's class is found are yours;
what `run.json` holds and what comes back are fixed by the wrapper's goal,
`.devbook/_tools/scenarios/README.md`, and
`.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## The suite

One test class per journey, in the E2E project, carrying the journey's address and the
signature `node .devbook/_tools/scenarios/signature.mjs <scenarios file>#<journey>` prints, and
one test per part, its display name exactly the part's `###` heading. Each part writes what it
did to a staging folder; xUnit v3 sets `TestContext.Current.TestState` before disposal.

```csharp
[Journey("<scenarios file>#<journey>", "<signature>")]
public sealed class GuestCheckoutJourney(AppFixture app) : JourneyPart(app)
{
    [Fact(DisplayName = "<part heading>")]
    public async Task Pays_as_guest() { /* steps */ await Shot("<label>"); }
}

public abstract class JourneyPart(AppFixture app) : IAsyncLifetime
{
    string Staging => Path.Combine(app.RepoRoot, ".evidence", "journey-staging");
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Dictionary<string, string> _shots = [];
    protected IPage Page { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Page = await app.NewPageAsync();

    protected async Task Shot(string label) =>
        await Page.ScreenshotAsync(new() { Path = _shots[label] = StagingFile(label), FullPage = true });

    public async ValueTask DisposeAsync()
    {
        var state = TestContext.Current.TestState!;
        var journey = GetType().GetCustomAttribute<JourneyAttribute>()!;
        var failed = state.Result == TestResult.Failed;
        string? failureShot = failed ? StagingFile("fail") : null;
        if (failureShot is not null) await Page.ScreenshotAsync(new() { Path = failureShot, FullPage = true });
        await File.WriteAllTextAsync(StagingFile("part", ".json"), JsonSerializer.Serialize(new
        {
            journey = journey.Address, journey.Signature, part = TestContext.Current.Test!.TestDisplayName,
            outcome = state.Result switch { TestResult.Passed => "passed", TestResult.Failed => "failed", _ => "not-run" },
            durationMs = _clock.ElapsedMilliseconds, message = failed ? string.Join("\n", state.ExceptionMessages ?? []) : null,
            shots = _shots, failureShot,
        }));
        await Page.Context.CloseAsync();
    }

    string StagingFile(string name, string extension = ".png") =>
        Path.Combine(Directory.CreateDirectory(Staging).FullName, $"{Guid.NewGuid():N}.{name}{extension}");
}
```

`AppFixture` is the suite's own, shared by every journey: it starts the AppHost with
`DistributedApplicationTestingBuilder`, opens pages against the frontend URL Aspire assigned, and
fails the run on server-side and browser errors, as ADR 0010 sets out. `JourneyAttribute` is a
class attribute holding `Address` and `Signature`.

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

    public async Task<IPage> NewPageAsync()
    {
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

Register it with `[assembly: AssemblyFixture(typeof(AppFixture))]` so the AppHost starts once per run.

## Run

```bash
rm -rf .evidence/journey-staging
dotnet test --project tests/<Company.Product>.E2ETests --filter-class "<journey classes>"
node tests/<Company.Product>.E2ETests/write-runs.mjs
```

A class filter runs whole journeys; never filter by method, since a journey with a part left out
writes nothing. `write-runs.mjs`, beside the E2E project, turns the staging folder into
`run.json` and the PNGs through devbook's own `writeRun`:

```js
import { readdir, readFile } from "node:fs/promises";
import path from "node:path";
import { parseScenariosFile, readProfiles, resolveInside, splitAddress } from "../../.devbook/_tools/scenarios/parse.mjs";
import { writeRun } from "../../.devbook/_tools/scenarios/report.mjs";
import { effectiveConfig, findRepoRoot, recordedConfig } from "../../.devbook/_tools/scenarios/setup.mjs";

const repoRoot = findRepoRoot(process.cwd());
const staging = resolveInside(repoRoot, ".evidence/journey-staging");
const ranAt = new Date().toISOString();
const profiles = await readProfiles(repoRoot);
const byJourney = new Map();
for (const name of (await readdir(staging)).filter((file) => file.endsWith(".part.json"))) {
    const part = JSON.parse(await readFile(path.join(staging, name), "utf8"));
    byJourney.set(part.journey, [...(byJourney.get(part.journey) ?? []), part]);
}
for (const [address, results] of byJourney) {
    const { path: file } = splitAddress(address);
    const journey = parseScenariosFile(await readFile(resolveInside(repoRoot, file), "utf8"), file).journeys.find((j) => j.id === address);
    const byTitle = new Map(results.map((result) => [result.part, result]));
    if (!journey || journey.parts.some((part) => !byTitle.has(part.title))) { console.log(`skipped ${address}: not run whole`); continue; }
    if (results.every((result) => result.outcome === "not-run")) continue;
    const parts = {}, captured = {}, failures = {};
    for (const part of journey.parts) {
        const result = byTitle.get(part.title);
        parts[part.anchor] = { outcome: result.outcome, durationMs: result.durationMs, failure: result.message ? { step: null, message: result.message } : undefined };
        for (const [label, png] of Object.entries(result.shots)) captured[label] = { path: png };
        if (result.failureShot) failures[part.anchor] = { path: result.failureShot };
    }
    let profile = process.env.SCENARIO_PROFILE || journey.setup.profile || "default", config = null;
    try { const resolved = effectiveConfig(journey, profiles.map, { override: process.env.SCENARIO_PROFILE }); profile = resolved.profile; config = recordedConfig(resolved); } catch { config = null; }
    const { folder, written } = await writeRun({ repoRoot, journey, signature: results[0].signature, ranAt, profile, effectiveConfig: config, parts, captured, failures });
    console.log(JSON.stringify({ journey: address, folder: path.relative(repoRoot, folder), written }));
}
```

A failure records `step: null`: xUnit has no `test.step`, so the run names the part, not the
step. `devbook:scenario-run`'s coverage check reads Playwright spec headers only, so it does not
see this suite; keep each class's signature current by hand when its journey changes.

## Return

Read each `run.json` the writer printed. One manifest item per journey and per PNG, paths
relative to the worktree root:

| Item | `claim` | `kind` | `path` | `outcome` |
| --- | --- | --- | --- | --- |
| The run | the journey's address, `<scenarios file>#<journey>` | `journey` | its `run.json` | `failed` when a part failed, `skipped` when none failed and one is `not-run`, else `passed` |
| A label this run took | the same | `screenshot` | the label's PNG | `captured` |
| A failed part's `failureShot` | the same | `screenshot` | `fail.<part>.png` | `failed` |

A label whose shot carries an earlier `ranAt` than the run's was not taken this time: leave it
out. Name every journey asked for that has no `run.json` from this run, one line each. Never
edit a journey, a test class, a `run.json`, or a PNG by hand.
