---
name: test-evidence
description: "Run this repository's tests and report, per test, the devbook chapter it proves, the level it proves it at, and whether it passed — as evidence manifest items. Use when: a flow's Build & Test phase runs the suites, recording a new test's failing run first, building the trace from chapters to test results, 'which chapters do the tests prove'."
goal: "Run the tests and say per test which chapter it proves, at which level, and whether it passed: return one evidence manifest item per test result — kind test, or red-run for a new test's deliberate failing run, the chapter address as claim, the result file's path under the git worktree root, outcome passed, failed, or skipped — in the version 1 shape devbook's evidence-manifest.schema.json fixes, and name every tests link no result answered."
title: "test-evidence Recipe: pytest"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, test-evidence, pytest, python, junit]
---
# Test Evidence: pytest

Run the pytest suites and tie each result to the chapter that links it. **Edit this file** —
the runner, its result format, and where results land are yours; what comes back is fixed by
the wrapper's goal and the manifest shape in
`.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Run

```bash
pytest --junitxml=.wip/evidence/tests/pytest.xml -o junit_family=xunit1
```

`xunit1` keeps the `file` attribute on each `<testcase>`, which the map below reads. A
collection error is no result: say so and return no items. For a new test's failing run — red
first, before the code that makes it pass — run only that test into its own folder:

```bash
pytest "<node id>" --junitxml=.wip/evidence/red/red.xml -o junit_family=xunit1
```

## Map

Every chapter's `tests` field lists `<level>:<runner>:<selector>` links; read them from the
graph `node .devbook/_tools/devbook-meta/build.mjs --print` writes to standard output. A
`pytest` link's selector is a node id, `<path>[::<Class>]::<test>`, or a shorter prefix naming a
file or a class. Build each `<testcase>`'s node id from its `file`, the class part of its
`classname` (what follows the module path), and its `name`: `tests/test_orders.py::TestOrder::test_total`.
A selector names a result when it equals that node id, equals it without a parametrize suffix
(`[…]`), or is a prefix of it ending at `::`. A test no link names is reported once, never
given a claim.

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
