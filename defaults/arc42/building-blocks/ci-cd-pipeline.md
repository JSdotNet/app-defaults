---
title: "Building Block: CI/CD Pipeline"
date: 2026-12-22
status: Accepted
tags: [building-blocks, ci-cd-pipeline, pipeline, ci-cd, nightly, c4, github-actions, dependabot, lock-files, auto-merge, rollback]
---
# Building Block: CI/CD Pipeline

The workflows that take a change from a pull request to every environment of the
[deployment view](../07-deployment-view.md). Part of the
[building-block view](../05-building-block-view.md).

```text
.github/
├── dependabot.yml
└── workflows/
    ├── pull-request.yml          # the required checks
    ├── deploy.yml                # main: build the images once, aspire deploy per environment
    ├── nightly.yml               # timings, evidence and the slow checks, once a night on main
    └── dependabot-lockfiles.yml  # regenerates lock files on Dependabot NuGet updates
```

## Workflows

GitHub Actions, in four parts:

1. **Pull request** — the required checks: locked restore, build (warnings are errors,
   [ADR 0001](../adr/0001-platform-and-build.md)), unit, architecture and integration tests, E2E
   when there is a UI ([ADR 0014](../adr/0014-testing.md)), `jsdotnet-c4 components --check` and
   `jsdotnet-c4 code --check` ([C4 Generator](c4-generator.md)), CodeQL and dependency review.
   Results and failure artifacts are published. The C4 container level starts the AppHost, so it
   stays out of CI and runs with devbook's `c4-update` ([ADR 0019](../adr/0019-generated-c4-model.md)).
2. **Main** — builds the images once and runs `aspire deploy` to each environment in order;
   a later environment deploys the same images, never a rebuild.
3. **After deploy** — the last job of `deploy.yml`: smoke checks against the health endpoints and
   the critical journeys;
   a hard failure triggers the [rollback](#rollback).
4. **Nightly** — `nightly.yml`, on a schedule against `main`
   ([ADR 0014](../adr/0014-testing.md)):
   - measures wall-clock time against a baseline and opens an issue on a regression; a timing
     never fails a merge;
   - publishes the run's evidence to `evidence/main`, which keeps only the latest run, so the
     workflow needs push rights to that branch;
   - at testing level 4, runs the journeys, budgets and benchmarks too slow for a pull request,
     and shows every proof fails without its claim.

- A failing main-branch workflow opens one GitHub issue with a stable title, skipped when an
  open one for that workflow exists; pull-request workflows report through their checks.
- The pipeline signs in to Azure through OpenID Connect federation with the GitHub
  Environment of each application environment; it holds no long-lived cloud credential.
- Official actions are pinned to their current major version and kept current by Dependabot.

## Dependency updates

Dependabot runs **weekly** for NuGet and GitHub Actions, and for npm when the app has a
`package.json`:

- minor and patch updates are **grouped** into one pull request per ecosystem;
- an **Aspire group** (`Aspire.*`) moves every Aspire package together, majors included, so
  the AppHost and its integrations never drift apart;
- a major update outside the Aspire group gets its own pull request.

```yaml
version: 2
updates:
  - package-ecosystem: nuget
    directory: /
    schedule: { interval: weekly }
    groups:
      aspire:
        patterns: ["Aspire.*"]
      minor-and-patch:
        update-types: [minor, patch]
  - package-ecosystem: github-actions
    directory: /
    schedule: { interval: weekly }
    groups:
      minor-and-patch:
        update-types: [minor, patch]
```

### Lock files on NuGet updates

Dependabot's NuGet updater rewrites `Directory.Packages.props` and the lock files of the
projects that reference the bumped package directly, but not the `CentralTransitive` pins that
transitive pinning ([ADR 0002](../adr/0002-package-management.md)) writes into every other
`packages.lock.json`. Locked restore then fails with NU1004 and the pull request arrives red.
The `dependabot-lockfiles.yml` workflow below fixes every Dependabot NuGet pull request:

- it regenerates every committed lock file with `dotnet restore --force-evaluate`, on the
  runner OS the pull-request restore uses, and commits the ones that changed;
- it pushes with `LOCKFILE_TOKEN`, a **Dependabot secret** holding a fine-grained or GitHub App
  token with Contents read/write on the repository. A push with `GITHUB_TOKEN` starts no
  workflow, and a dispatched CodeQL run does not produce the required `CodeQL` check, so the
  pull request would stay blocked;
- it fails when the secret is missing, and skips the run its own push starts, whose actor is
  the token's owner rather than `dependabot[bot]`.

Dependabot stops rebasing a branch someone else pushed to; comment `@dependabot recreate` for
a fresh one, which the workflow fixes again.

```yaml
name: Dependabot lock files
on:
  pull_request:
    types: [opened, synchronize, reopened]
    branches: [main]
permissions:
  contents: read
concurrency:
  group: dependabot-lockfiles-${{ github.event.pull_request.number }}
  cancel-in-progress: true
jobs:
  lockfiles:
    if: ${{ github.actor == 'dependabot[bot]' && startsWith(github.head_ref, 'dependabot/nuget/') }}
    runs-on: ubuntu-latest # the OS the pull-request restore runs on
    steps:
      - name: Require the push token
        env: { LOCKFILE_TOKEN: "${{ secrets.LOCKFILE_TOKEN }}" }
        run: |
          [ -n "$LOCKFILE_TOKEN" ] || { echo "::error::LOCKFILE_TOKEN Dependabot secret is not set"; exit 1; }
      - uses: actions/checkout@v7
        with:
          ref: ${{ github.head_ref }}
          token: ${{ secrets.LOCKFILE_TOKEN }}
      - uses: actions/setup-dotnet@v6
        with: { global-json-file: global.json }
      - run: dotnet restore --force-evaluate
      - name: Push the lock files
        env: { BRANCH: "${{ github.head_ref }}" }
        run: |
          git add -- '*packages.lock.json'
          git diff --cached --quiet && exit 0
          git config user.name 'github-actions[bot]'
          git config user.email '41898282+github-actions[bot]@users.noreply.github.com'
          git commit -m 'build(deps): regenerate the lock files for the bump'
          git push origin "HEAD:$BRANCH"
```

## Auto-merge

- A pull request merges automatically once every check the branch ruleset requires is green;
  auto-merge never bypasses a required check or a review the ruleset demands.
- A draft is never merged. Marking it ready for review starts auto-merge; converting it back
  to a draft stops it.
- Dependabot's grouped updates take the same path: green checks merge them, red checks leave
  them for a person.

## Rollback

- **Roll back only while the schema is unchanged**: redeploy the previous images with
  `aspire deploy`, or shift traffic back to the previous Container Apps revision.
- **After a migration has run, fix forward** with a new change; a migration is never reversed
  in production ([ADR 0005](../adr/0005-persistence.md)).
- A risky feature ships behind a flag ([08 Feature flags](../08-crosscutting-concepts.md#feature-flags)),
  so turning it off is the first rollback.
