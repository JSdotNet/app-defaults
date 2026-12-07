---
title: "Evidence Procedure Recipes"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, manifest, adr-0010]
---
# Evidence Procedure Recipes

ADR 0010 shows a test's proof through devbook's evidence procedures. Devbook fixes each
procedure's goal and its output, the version 1 evidence manifest in
`.devbook/_tools/devbook-meta/evidence-manifest.schema.json`, and seeds one recipe; the app owns
the recipe in `.agents/skills/<name>.md`. The files beside this one are recipes for runners and
stores devbook's seed does not cover.

| Procedure | devbook's seed | Variants here |
|---|---|---|
| `test-evidence` | `dotnet test` with TRX | [JUnit for JS](test-evidence-junit.md) (Vitest, Jest) · [pytest](test-evidence-pytest.md) |
| `journey-run` | Playwright Test through devbook's reporter | [xUnit with `Microsoft.Playwright`](journey-run-xunit-playwright.md) |
| `proof` | none | [Proven Domain Rules report](proof-proven-domain-rules.md) · [Stryker.NET mutation report](proof-stryker.md) |
| `perf-evidence` | query-count TRX and BenchmarkDotNet JSON | [k6](perf-evidence-k6.md) |
| `publish-evidence` | orphan branch `evidence/main`, CI artifact for feature runs | [CI artifacts only](publish-evidence-ci-artifact.md) · [Azure Blob Storage](publish-evidence-azure-blob.md) |

## Adopting a variant

1. Adopt the procedure through `devbook:update` (or `devbook:init`), which writes devbook's seed
   to `.agents/skills/<name>.md` and the host wrappers beside it.
2. Replace `.agents/skills/<name>.md` with the variant, front matter included. The `name`,
   `description` and `goal` keys are devbook's, verbatim; the other four keys serve this
   catalog and do nothing in `.agents/skills/`. Devbook then records the file as customized and
   never overwrites it.
3. Fill in what the variant marks with `<…>`, run it once, and check the manifest it returns:

   ```bash
   node .devbook/_tools/devbook-meta/evidence-manifest.mjs <manifest.json>
   ```

A variant changes how a procedure runs, never what it returns. When devbook changes a goal or
the manifest version, the variant here changes with it, and an app that copied one compares its
copy against the new goal.
