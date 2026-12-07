---
name: publish-evidence
description: "Publish every evidence file a run produced — captures, journey runs and shots, test results — where a reviewer can open it after the worktree is gone, pinned to the commit it proves, and write the run's evidence manifest. Use when: a flow's Verify phase has finished capture and journeys, the nightly build publishes evidence/main, 'publish the evidence', a pull request needs links to its screenshots."
goal: "Put every evidence file a run produced where a reviewer can open it after the worktree is gone, pinned to the commit it proves, and write the manifest: one manifest.json in the version 1 shape devbook's evidence-manifest.schema.json fixes, beside the files it lists, every item naming its kind, its path relative to the manifest, and its outcome, and a claim wherever the producing procedure named one; read nothing from outside the git worktree root; and when publishing fails, leave the files at their local paths and say that they are local and why."
title: "publish-evidence Recipe: CI Artifacts Only"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, publish-evidence, ci, github-actions, artifacts]
---
# Publish Evidence: CI Artifacts Only

Copy a run's evidence out of the worktree into a CI artifact and index it, with no evidence
branch: for a repository whose CI token may not push branches, or that keeps evidence no longer
than its CI retention. **Edit this file** — the workflow and the retention are yours; what comes
back is fixed by the wrapper's goal and `.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Where it goes

| The run | Destination | Kept |
| --- | --- | --- |
| The nightly build of the default branch, and every pull request build | a CI artifact `evidence-<short-sha>`; the manifest's `artifact` is its URL | the artifact's `retention-days` |
| A run on a person's machine | nowhere: the files stay local | until the worktree goes — say so |

A reviewer opens an artifact as a zip download, so a pull request links the evidence and never
shows an image inline. Nothing here is committed to a code branch, and `policy["evidence.featureBranch"]`
has no effect.

## Assemble

One folder per run, `.wip/evidence/publish/<short-sha>/`, `<short-sha>` the commit the run
proved (`git rev-parse --short HEAD`, the tree clean). Copy in what the run's procedures
returned — never a file outside the worktree root:

```
<short-sha>/
├─ manifest.json
├─ capture/        capture's checkpoints and failures, their names kept
├─ journeys/       each <scenarios file without .md>/<journey>/ folder journey-run wrote, path kept
└─ tests/          test-evidence's result files, red/ beside them
```

Write `manifest.json`: `branch`, `commit`, `ranAt` (the run's start), `depth` (the depth Verify
ran), and one item per file, `path` relative to the folder. Validate it; an invalid manifest is a
failed publish:

```bash
node .devbook/_tools/devbook-meta/evidence-manifest.mjs .wip/evidence/publish/<short-sha>/manifest.json
```

## Journey runs

With this procedure adopted, a journey's run folder is published, never committed. Keep the run
folders out of git, once, in the commit that adopts it:

```bash
printf '%s\n' '.devbook/domain/**/scenarios/*/' '.devbook/domain/**/scenarios.*/*/' >> .gitignore
git rm -r -q --cached --ignore-unmatch -- ':(glob).devbook/domain/**/scenarios/*/**' ':(glob).devbook/domain/**/scenarios.*/*/**'
```

The devbook viewers read a journey's run from `evidence/main` or the chapter's tree; with neither,
they show the journey as not run.

## The workflow

<!-- Copy this block to .github/workflows/evidence.yml and replace the "Produce the evidence"
     step with the commands that run your suites and write .wip/evidence/publish/<short-sha>/
     with its manifest. Then delete this comment. -->

```yaml
name: evidence
on:
  schedule: [{ cron: "17 3 * * *" }]
  workflow_dispatch:
  pull_request:
permissions:
  contents: read
jobs:
  evidence:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - name: Produce the evidence
        run: echo "Replace with the commands that write .wip/evidence/publish/<short-sha>/" && exit 1
      - id: sha
        run: echo "short=$(git rev-parse --short HEAD)" >> "$GITHUB_OUTPUT"
      - id: files
        uses: actions/upload-artifact@v4
        with:
          name: evidence-${{ steps.sha.outputs.short }}
          path: .wip/evidence/publish/${{ steps.sha.outputs.short }}/
          retention-days: 30
      - name: Point the manifest at the artifact
        env:
          DIR: .wip/evidence/publish/${{ steps.sha.outputs.short }}
          URL: ${{ steps.files.outputs.artifact-url }}
        run: |
          jq --arg url "$URL" '.artifact = $url' "$DIR/manifest.json" > manifest.json
          node .devbook/_tools/devbook-meta/evidence-manifest.mjs manifest.json
      - uses: actions/upload-artifact@v4
        with:
          name: evidence-manifest-${{ steps.sha.outputs.short }}
          path: manifest.json
          retention-days: 30
```

On `pull_request` the checkout is the merge commit; use `github.event.pull_request.head.sha`
for `<short-sha>` where the evidence must name the branch's own commit.

## Return

The manifest's path, and where each file now opens: the artifact URL, or — when nothing was
uploaded — the local folder and the reason. An upload that failed is that reason: leave the
folder in place, report every item at its local path, and never call a local file published.
