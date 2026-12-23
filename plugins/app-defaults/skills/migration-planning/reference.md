# Migration plan templates

## Plan

The two steps are examples of the form; replace them with the repository's own.

```markdown
# Migration: <area> to the defaults

## End state
| Area | As-is | To-be | Doc id |
|---|---|---|---|

## Steps
| # | Step (one pull request) | Depends on | Proof | Doc id |
|---|---|---|---|---|
| 1 | Add Central Package Management and lock files | — | Locked restore passes in CI | 0002-package-management |
| 2 | Rename `DomainModels/` to `Domain/` and `Orders.Abstractions` to `Orders.Contracts` | 1 | Build and Orders tests pass unchanged | 0004-solution-structure |

## Risks
| Risk | Mitigation |
|---|---|
```

## Progress update

```markdown
## Migration update: <date>
- Done: steps 1–2 (PRs …)
- Next: step 3
- Blocked: … (what unblocks it)
- Gaps still open: …
```

## Rules of thumb

- One module or use case at a time; the old and new shape may coexist between steps,
  never inside one use case.
- Tests move with the code they cover and pass before the old code is deleted.
- A performance-sensitive path gets a measurement before and after its step.
