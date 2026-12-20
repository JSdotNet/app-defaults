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
| 5 | Register the Orders handlers through `AddHandlers`, move their validation onto the commands, and drop MediatR and FluentValidation | 4 | A test resolves every handler inside the decorators, in order; a refused rule keeps its id in the 400 | 0006-application-layer |
| 6 | Let the Orders repositories write in the unit of work, handle the domain events in the events decorator, and keep an outbox only if a handler becomes `[Durable]` | 5 | A refusing event handler leaves nothing of the command behind | 0005-persistence-and-messaging |
| 7 | Move the Orders queries onto `IOrderReads` | 6 | An architecture test finds no query handler that takes a repository | 0005-persistence-and-messaging |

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
