# Migration plan templates

## Plan

```markdown
# Migration: <area> to the defaults

## End state
| Area | As-is | To-be | Doc id |
|---|---|---|---|

## Steps
| # | Step (one pull request) | Depends on | Proof | Doc id |
|---|---|---|---|---|
| 1 | Add Central Package Management and lock files | — | Locked restore passes in CI | 0001-platform-and-build |
| 2 | Rename `DomainModels/` to `Domain/` and `Orders.Abstractions` to `Orders.Contracts` | 1 | Build and Orders tests pass unchanged | 0003-solution-structure |
| 3 | Fold `Orders.Data.Postgres` into `Orders/Storage/`, with folder rules in the architecture tests | 2 | Architecture and integration tests pass | 0005-persistence-and-messaging |
| 4 | Turn `SubmitOrder` into one file: command, response, handler and endpoint | 3 | Its tests pass with only the type names changed | 0003-solution-structure |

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
