---
name: publish-evidence
description: "Publish every evidence file a run produced — captures, journey runs and shots, test results — where a reviewer can open it after the worktree is gone, pinned to the commit it proves, and write the run's evidence manifest. Use when: a flow's Verify phase has finished capture and journeys, the nightly build publishes evidence/main, 'publish the evidence', a pull request needs links to its screenshots."
goal: "Put every evidence file a run produced where a reviewer can open it after the worktree is gone, pinned to the commit it proves, and write the manifest: one manifest.json in the version 1 shape devbook's evidence-manifest.schema.json fixes, beside the files it lists, every item naming its kind, its path relative to the manifest, and its outcome, and a claim wherever the producing procedure named one; read nothing from outside the git worktree root; and when publishing fails, leave the files at their local paths and say that they are local and why."
title: "publish-evidence Recipe: Azure Blob Storage"
date: 2026-12-07
status: Accepted
tags: [testing, evidence, devbook, procedures, recipes, publish-evidence, azure, blob-storage, managed-identity, retention]
---
# Publish Evidence: Azure Blob Storage

Copy a run's evidence out of the worktree into an Azure Storage container and index it: for a
repository whose evidence must stay inside its own tenant, under its own access and retention
rules. **Edit this file** — the account, the container, and the retention are yours; what comes
back is fixed by the wrapper's goal and `.devbook/_tools/devbook-meta/evidence-manifest.schema.json`.

## Where it goes

One container, `evidence`, in a storage account the app's infrastructure declares (ADR 0002),
with public access off. Every run is one folder, the manifest beside the files it lists, so the
manifest has no `artifact` field:

| The run | Blob prefix | Kept |
| --- | --- | --- |
| The nightly build of the default branch | `<repo>/main/<short-sha>/` | the latest run only: the prefix is emptied before each upload |
| A feature branch in CI | `<repo>/branches/<branch-slug>/<short-sha>/` | a lifecycle rule deletes `branches/` blobs `<N>` days after their last write |
| A run on a person's machine | nowhere: the files stay local | until the worktree goes — say so |

`<repo>` is the repository's name and `<branch-slug>` its branch lowercased, every run of
characters other than `a-z0-9` one `-`, trimmed of `-`. The commit in the path pins every file to
the commit it proves. Nothing here is committed to a code branch.

## Assemble

One folder per run, `.wip/evidence/publish/<short-sha>/`, `<short-sha>` the commit the run
proved (`git rev-parse --short HEAD`, the tree clean). Copy in what the run's procedures
returned — never a file outside the worktree root — as `capture/`, `journeys/` (each journey's
run folder, path kept) and `tests/`, then write `manifest.json`: `branch`, `commit`, `ranAt`,
`depth`, and one item per file, `path` relative to the folder. Validate it; an invalid manifest is
a failed publish:

```bash
node .devbook/_tools/devbook-meta/evidence-manifest.mjs .wip/evidence/publish/<short-sha>/manifest.json
```

## Upload

Sign in without a key: in CI, OpenID Connect federation (`azure/login`) to an identity holding
**Storage Blob Data Contributor** on the container; on a machine, `az login`. Never a connection
string or an account key (ADR 0002).

```bash
set -euo pipefail
SHA=$(git rev-parse --short HEAD); ACCOUNT=<account>; PREFIX=<repo>/branches/<branch-slug>/$SHA
# nightly: PREFIX=<repo>/main/$SHA, after emptying <repo>/main/:
#   az storage blob delete-batch --account-name "$ACCOUNT" --source evidence --pattern "<repo>/main/*" --auth-mode login
az storage blob upload-batch --account-name "$ACCOUNT" --destination evidence \
  --destination-path "$PREFIX" --source ".wip/evidence/publish/$SHA" --auth-mode login --overwrite
echo "https://$ACCOUNT.blob.core.windows.net/evidence/$PREFIX/"
```

A reviewer opens a file with their own Entra sign-in (Storage Blob Data Reader), or through a
user delegation SAS that expires, made on request and never stored:

```bash
az storage blob generate-sas --account-name <account> --container-name evidence --name "<prefix>/<path>" \
  --permissions r --expiry <UTC, at most 7 days out> --as-user --auth-mode login --full-uri
```

An image a pull request shows inline needs such a link, which stops working when it expires:
link the evidence instead, and show at most a frame a reviewer can open.

## Journey runs

With this procedure adopted, a journey's run folder is published, never committed. Keep the run
folders out of git, once, in the commit that adopts it:

```bash
printf '%s\n' '.devbook/domain/**/scenarios/*/' '.devbook/domain/**/scenarios.*/*/' >> .gitignore
git rm -r -q --cached --ignore-unmatch -- ':(glob).devbook/domain/**/scenarios/*/**' ':(glob).devbook/domain/**/scenarios.*/*/**'
```

The devbook viewers read a journey's run from `evidence/main` or the chapter's tree; with neither,
they show the journey as not run.

## Return

The manifest's path, and where each file now opens: the blob URL prefix, or — when nothing was
uploaded — the local folder and the reason. A sign-in or an upload that failed is that reason:
leave the folder in place, report every item at its local path, and never call a local file
published.
