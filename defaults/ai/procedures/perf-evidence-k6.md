---
name: perf-evidence
description: "Run the count tests and benchmarks this repository's quality scenarios name, and report per scenario the value measured against its budget, as evidence manifest items. Use when: a nightly or performance run measures the quality scenarios, a query-count or benchmark result must reach the trace, 'are we within budget', 'measure the quality scenarios'."
goal: "Measure the counts and benchmarks quality scenarios name: run every count and bench test a quality scenario's tests field links, and return one evidence manifest item of kind perf per link run — the scenario's chapter address as claim, the result file's path under the git worktree root, value as measured, budget as the most it may be, unit as what both count, outcome passed when value is within budget, failed when it is over, skipped with no value when the test did not run — in the version 1 shape devbook's evidence-manifest.schema.json fixes, and name every count or bench link no result answered."
title: "perf-evidence Recipe: k6"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, perf-evidence, k6, load-testing, benchmarks, aspire]
---
# Perf Evidence: k6

Measure what the quality scenarios promise, a bench as a k6 script against the running app.
**Edit this file** — the scripts, the environment, and the statistic each budget holds are
yours; what comes back is fixed by the wrapper's goal and the manifest shape in
`.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Run

A quality scenario's `tests` carry `bench:k6:<script path>` and `count:dotnet:<selector>` links;
read them, with each scenario's address, from the graph
`node .devbook/_tools/devbook-meta/build.mjs --print` writes to standard output. `k6` is not
among devbook's known runners, so the devbook check warns once that it has no run command; the
link is still valid.

**Benches.** Each script declares its budget as one threshold on the metric the scenario names:

```js
export const options = {
  vus: 10, duration: "30s",
  thresholds: { http_req_duration: ["p(95)<200"] },
};
```

Start the app with `aspire start`, read the URL Aspire assigned to the endpoint under test, and
run each script against it, never against a hard-coded port (ADR 0010):

```bash
k6 run --summary-export .wip/evidence/perf/k6/<script name>.json -e BASE_URL=<assigned URL> <script path>
```

Read the summary: `metrics.<metric>.<statistic>` is the value, `http_req_duration` and
`p(95)` above, in milliseconds; the threshold's number is the budget. A script with no threshold of the
form `<statistic><<number>`, as `p(95)<200`, has no budget: list it. Ignore k6's own exit code for
the outcome: a crossed threshold is a `failed` item, never a failed run.

**Counts.** A k6 run measures time, not how many queries one request costs. Keep counts in the
.NET suite: each count test writes `perf: <value> of <budget> <unit>` to its output and asserts
it.

```bash
dotnet test --filter "FullyQualifiedName~<selector>" --logger "trx;LogFileName=count.trx" --results-directory .wip/evidence/perf
```

Read the line from the TRX `UnitTestResult` whose `testName` the selector names, under
`Output/StdOut`.

## Return

One manifest item per link run, paths relative to the worktree root:

| Field | Value |
| --- | --- |
| `claim` | the quality scenario's address, `<path>#<slug>` |
| `kind` | `perf` |
| `path` | the k6 summary or TRX file the value came from |
| `value`, `budget`, `unit` | as measured, and as the threshold or the line says; `ms` for a duration |
| `outcome` | `passed` when `value` ≤ `budget`, `failed` when over, `skipped` with no `value` when the script or test did not run |

A failed start of the app or a build error is no result: say so and return no items. Then list
every `count` or `bench` link no result answered, and every script with no budget. Never write a
chapter, and never drop a value over budget. Per ADR 0010 a timing opens an issue and never
fails a merge, so run benches nightly, not in the pull request build.
