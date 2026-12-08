# 2. Deliver

```meta
rating: adopted
type: stage
```

A change from its pull request to its merge.

## Pull Request through pr-jsdotnet

```meta
rating: adopted
type: skill
stage: [integrate]
evidence: recorded
depends-on: [".devbook/tech/tooling.md#claude-code"]
date: 2026-12-08
```

Every pull request is opened by the `pr-jsdotnet` skill with `gh pr create`, under the JSdotNet
account, never by a host's own pull request tool.

- **Used for** — opening each pull request with a Conventional Commits title.
- **Adopted by** — every agent session, per `AGENTS.md`.
- **Evidence** — the pull requests on the repository are authored by JSdotNet.
- **Limits** — merging is `auto-merge.yml`'s once CI is green, never the agent's.

## Copilot CI Follow-Up

```meta
rating: candidate
type: workflow
stage: [integrate]
evidence: none
depends-on: [".devbook/tech/tooling.md#github-copilot"]
date: 2026-12-08
```

`.github/github-app.yml` asks Copilot to build before opening a pull request, then watch its
checks and push corrective commits, up to three times.

- **Used for** — keeping a Copilot pull request green without a person.
- **Adopted by** — configured; no run is on record.
- **Evidence** — none yet.
- **Moves up when** — a Copilot pull request is fixed by its own follow-up commit.
- **Limits** — never force-pushes.
