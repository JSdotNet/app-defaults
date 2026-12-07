---
name: proof
description: "Show that each proving test in this repository fails when the claim it proves is switched off, and report a verdict per chapter or rule — PROVEN, VACUOUS, MISWIRED, or INCONCLUSIVE — as evidence manifest items. Use when: a nightly or guarded run proves the invariants, a test may be vacuous, 'would this test fail without the rule', 'prove the rules'."
goal: "Show each proving test fails without its claim: run every proving test twice, its claim on and then switched off, and return one evidence manifest item of kind proof per claim — the chapter address, or rule:<id> where only the rule id is known, as claim; the proof report's path under the git worktree root; verdict PROVEN when every proving test passed with the claim on and failed on an assertion with it off, VACUOUS when one passed with it off, MISWIRED when one failed with it off but never reached the claim, INCONCLUSIVE when one failed with it off on anything but an assertion; outcome passed for PROVEN and failed otherwise — in the version 1 shape devbook's evidence-manifest.schema.json fixes, and name every claim whose test failed with the claim on, which has no verdict."
title: "proof Recipe: Stryker.NET Mutation Report"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, proof, stryker, mutation-testing, invariants]
---
# Proof: Stryker.NET

Prove each test can fail by mutating the code at each invariant's `Enforced at:` line: a mutant
is the claim switched off, and the proving test must kill it. **Edit this file** — the projects,
the mutation scope, and the tool's settings are yours; what comes back is fixed by the wrapper's
goal and the manifest shape in `.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Run

Read each invariant chapter's address, `tests`, and `Enforced at:` line from the graph
`node .devbook/_tools/devbook-meta/build.mjs --print` writes to standard output and from the
chapter's text. `Enforced at:` names a type and member, such as `Order.AddLine()`; find the file
that declares it and the member's line span. Then mutate only those files, run only the claims'
unit tests, and write the JSON report:

```bash
dotnet tool run dotnet-stryker \
  --project <Company.Product>.<Module>.Domain.csproj \
  --test-project tests/<Company.Product>.<Module>.UnitTests/<Company.Product>.<Module>.UnitTests.csproj \
  --mutate "**/<File>.cs" --reporter json --output .wip/evidence/proof/stryker
```

Stryker.NET is a local tool in `.config/dotnet-tools.json`. The report lands as
`.wip/evidence/proof/stryker/reports/mutation-report.json`, in the
[mutation-testing-elements](https://github.com/stryker-mutator/mutation-testing-elements) schema:
`files.<path>.mutants[]` with `status`, `location.start.line`, `location.end.line` and
`killedBy[]`, and `testFiles.<path>.tests[]` naming each test id. A build error, or a run whose
initial test run failed, is no result: say so and return no items.

## Map

A claim's mutants are those in the file that declares its `Enforced at:` member whose lines fall
inside that member's span; its proving tests are those its `tests` links name. Per mutant:

| Mutant | Reads as |
| --- | --- |
| `Killed`, by a proving test | `PROVEN` |
| `Killed`, by other tests only | `MISWIRED` — a proving test never reached the claim |
| `Survived` | `VACUOUS` — the proving tests passed with the claim switched off |
| `NoCoverage` | `MISWIRED` |
| `Timeout`, `RuntimeError` | `INCONCLUSIVE` — it failed, but not on an assertion |
| `CompileError`, `Ignored` | left out |

A claim with no mutant left is no proof: list it, give it no item.

## Return

One manifest item per claim, paths relative to the worktree root:

| Field | Value |
| --- | --- |
| `claim` | the chapter address, `<path>#<slug>`, or `rule:<id>` when the chapter has a `rule` |
| `kind` | `proof` |
| `path` | `.wip/evidence/proof/stryker/reports/mutation-report.json` |
| `verdict` | the weakest across the claim's mutants: `VACUOUS`, then `MISWIRED`, then `INCONCLUSIVE`, then `PROVEN` |
| `outcome` | `passed` for `PROVEN`, `failed` for the rest |

Beside the items, name the mutant (mutator and line) behind every verdict but `PROVEN`. Then list
every claim whose proving test failed before any mutation — an ordinary red test,
`test-evidence`'s to report — and every invariant without an `Enforced at:` line. Never write a
chapter.
