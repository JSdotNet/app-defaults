# Gap analysis report

## Gap table

The row is an example of the form; replace it with what the repository does.

| # | Area | The repository | The default | Doc id | Priority |
|---|---|---|---|---|---|
| 1 | Solution shape | Layered `Domain`/`Application`/`Infrastructure` projects | Modular monolith with one file per use case; a small app has one module | `0004-solution-structure` | High |

Areas to cover: solution shape, module layout, application layer, API, persistence, configuration and secrets,
observability, security, frontend, tests, build policy, agent setup.

## Uncovered

List each concern no document governs, with the ADR title proposed for it.

## Plan

Order the gaps so a fix never builds on a gap still open: build and structure first, then
cross-cutting concerns, then style. Each item names its gap numbers and the doc ids the fix
follows. Re-run the analysis after the plan lands to confirm each gap closed.
