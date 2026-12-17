---
name: proof
description: "Show that each proving test in this repository fails when the claim it proves is switched off, and report a verdict per chapter or rule — PROVEN, VACUOUS, MISWIRED, or INCONCLUSIVE — as evidence manifest items. Use when: a nightly or guarded run proves the invariants, a test may be vacuous, 'would this test fail without the rule', 'prove the rules'."
goal: "Show each proving test fails without its claim: run every proving test twice, its claim on and then switched off, and return one evidence manifest item of kind proof per claim — the chapter address, or rule:<id> where only the rule id is known, as claim; the proof report's path under the git worktree root; verdict PROVEN when every proving test passed with the claim on and failed on an assertion with it off, VACUOUS when one passed with it off, MISWIRED when one failed with it off but never reached the claim, INCONCLUSIVE when one failed with it off on anything but an assertion; outcome passed for PROVEN and failed otherwise — in the version 1 shape devbook's evidence-manifest.schema.json fixes, and name every claim whose test failed with the claim on, which has no verdict."
title: "proof Recipe: Proven Domain Rules Report"
date: 2026-12-17
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, proof, proven-domain-rules, rule-knockout, invariants]
---
# Proof: Proven Domain Rules

Prove each test can fail, through the
[`JSdotNet.Domain.Testing`](../../../src/JSdotNet.Domain.Testing/README.md) package: every
`[ProofFact]` runs its body with its rule on and again with it knocked out, and writes the verdict.
[08 Domain model](../../arc42/08-crosscutting-concepts.md#domain-model) says how a rule is written
and [08 Testing](../../arc42/08-crosscutting-concepts.md#testing) how it is proved. **Edit this
file** — which test projects carry proofs is yours; what comes back is fixed by the wrapper's
goal and the manifest shape in `.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Run

```bash
dotnet test --project tests/<Company.Product>.<Module>.UnitTests --results-directory .evidence/proof
```

One run per test project that holds `[ProofFact]` tests. Each writes `rule-proofs.json` to
`TestResults/` in its output folder, rewritten whole on every run; copy it to
`.evidence/proof/<project>.rule-proofs.json` before the next project runs. A build error,
or a project that wrote no report, is no result: say so.

The report, `schemaVersion` 1:

```json
{ "schemaVersion": 1, "ruleOffCases": 3, "ruleOffSeconds": 1.75,
  "rules": [ { "id": "ordering.order.total-not-negative", "verdict": "PROVEN",
      "tests": [ { "name": "Company.Product.Orders.UnitTests.OrderTests.Total_never_goes_negative", "verdict": "PROVEN", "seconds": 0.25 } ] } ] }
```

## Map

A claim is an invariant chapter. Read each chapter's address, `rule`, and `tests` from the graph
`node .devbook/_tools/devbook-meta/build.mjs --print` writes to standard output. A report row's
`id` belongs to the chapter whose `rule` names it; one no chapter names is claimed as
`rule:<id>`.

Take the verdict from the row's own `verdict`: the package combines its tests in devbook's order,
`VACUOUS`, then `MISWIRED`, then `INCONCLUSIVE`, then `PROVEN`. A row reads `BROKEN` when one of
its tests failed with its rule on; that test gives the claim no verdict and is
`test-evidence`'s to report. For a `BROKEN` row, take the weakest verdict across its other
`tests[].verdict` in the same order; a row whose every test is `BROKEN` gets no item.

## Return

One manifest item per claim, paths relative to the worktree root:

| Field | Value |
| --- | --- |
| `claim` | the chapter address, `<path>#<slug>`, or `rule:<id>` |
| `kind` | `proof` |
| `path` | the copied `rule-proofs.json` the row is in |
| `verdict` | the row's verdict, as Map reads it |
| `outcome` | `passed` for `PROVEN`, `failed` for the rest |

Beside the items, name the test behind every verdict but `PROVEN`. Then list every claim with a
`BROKEN` test — an ordinary red test — and every chapter with a `rule` no report row names.
Never write a chapter.
