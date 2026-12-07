---
name: test-evidence
description: "Run this repository's tests and report, per test, the devbook chapter it proves, the level it proves it at, and whether it passed — as evidence manifest items. Use when: a flow's Build & Test phase runs the suites, recording a new test's failing run first, building the trace from chapters to test results, 'which chapters do the tests prove'."
goal: "Run the tests and say per test which chapter it proves, at which level, and whether it passed: return one evidence manifest item per test result — kind test, or red-run for a new test's deliberate failing run, the chapter address as claim, the result file's path under the git worktree root, outcome passed, failed, or skipped — in the version 1 shape devbook's evidence-manifest.schema.json fixes, and name every tests link no result answered."
title: "test-evidence Recipe: JUnit XML for JavaScript (Vitest, Jest)"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, test-evidence, junit, vitest, jest, javascript]
---
# Test Evidence: JUnit XML for JavaScript

Run the JavaScript suites and tie each result to the chapter that links it. **Edit this file**
— the runner, its result format, and where results land are yours; what comes back is fixed by
the wrapper's goal and the manifest shape in
`.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Run

Every result lands as JUnit XML under `.wip/evidence/tests/`, its `classname` the spec path
relative to the suite's root and its `name` the test title. A build or collection error is no
result: say so and return no items.

**Vitest.** In `vitest.config.ts`:

```ts
test: {
  reporters: ["default", ["junit", { classnameTemplate: "{filepath}" }]],
  outputFile: { junit: ".wip/evidence/tests/vitest.xml" },
},
```

```bash
npx vitest run
```

**Jest**, with `jest-junit` among the dev dependencies:

```bash
JEST_JUNIT_OUTPUT_DIR=.wip/evidence/tests JEST_JUNIT_OUTPUT_NAME=jest.xml \
JEST_JUNIT_CLASSNAME="{filepath}" JEST_JUNIT_TITLE="{title}" \
npx jest --reporters=default --reporters=jest-junit
```

For a new test's failing run — red first, before the code that makes it pass — run only that
test into its own folder: `npx vitest run <spec> -t "<name>" --outputFile.junit=.wip/evidence/red/red.xml`,
or the Jest command with `JEST_JUNIT_OUTPUT_DIR=.wip/evidence/red`, `<spec> -t "<name>"`
appended.

## Map

Every chapter's `tests` field lists `<level>:<runner>:<selector>` links; read them from the
graph `node .devbook/_tools/devbook-meta/build.mjs --print` writes to standard output. For each
`vitest` or `jest` link, `<spec path>` or `<spec path>#<test name>`, match it against each
`<testcase>`: the spec path equals its `classname`, both with forward slashes, and the test
name, when given, equals its `name` or the last ` > ` segment of it. A test no link names is
reported once, never given a claim.

## Return

One manifest item per matched result, paths relative to the worktree root:

| Field | Value |
| --- | --- |
| `claim` | the chapter address that links the test, `<path>#<slug>` |
| `kind` | `test`; `red-run` for the failing run above |
| `path` | the XML file the result is in |
| `outcome` | a `<failure>` or `<error>` child → `failed`, `<skipped>` → `skipped`, none → `passed` |

Beside the items, say per claim the level its link names. Then list every `tests` link no
result answered — a link to a test that did not run or does not exist — one line each. Never
write a chapter, and never drop a failed result.
