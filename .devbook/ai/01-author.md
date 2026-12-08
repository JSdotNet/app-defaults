# 1. Author

```meta
rating: adopted
type: stage
```

A change is written and checked before a pull request exists.

## Agent Session per Worktree

```meta
rating: adopted
type: practice
stage: [code, verify]
feeds: [".devbook/ai/02-deliver.md#pull-request-through-pr-jsdotnet: the change"]
evidence: recorded
depends-on: [".devbook/tech/tooling.md#claude-code"]
date: 2026-12-08
```

Each change is made by an agent in a git worktree of its own, then built and tested there.

- **Used for** — code in `src/` and `tests/`, defaults in `defaults/`, skills and rules.
- **Adopted by** — the maintainer, on most recent changes.
- **Evidence** — the merged pull requests from worktree branches.
- **Limits** — the agent never merges; the CI gate and review decide.

## Defaults Served While Editing

```meta
rating: adopted
type: mcp-server
stage: [specify, code]
evidence: recorded
depends-on: [".devbook/tech/shared.md#model-context-protocol"]
date: 2026-12-08
```

The repository's `.mcp.json` runs the server from source over the working tree, so the agent
answers from the defaults as they stand on the branch.

- **Used for** — citing ADRs while changing code here, and trying a changed default before it merges.
- **Adopted by** — every session started in this repository.
- **Evidence** — `AGENTS.md` makes the server the first source; sessions cite ADR numbers.
- **Limits** — when it does not start, the agent reads `defaults/index.json` and says so.

## Instructions Wrapped per Host

```meta
rating: adopted
type: guardrail
layer: [harness]
evidence: recorded
depends-on: [".devbook/tech/tooling.md#claude-code", ".devbook/tech/tooling.md#github-copilot"]
date: 2026-12-08
```

One `AGENTS.md` and one copy of each path-scoped rule in `.agents/rules/`, wrapped for Claude
Code and GitHub Copilot.

- **Used for** — every session in either host, whatever the stage.
- **Adopted by** — both hosts, from the files in the repository.
- **Evidence** — `CLAUDE.md`, `.claude/rules/` and `.github/instructions/` point at the one copy.
- **Limits** — a rule states each instruction once; wrappers hold no text of their own.
