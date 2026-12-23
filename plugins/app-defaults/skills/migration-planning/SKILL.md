---
name: migration-planning
description: "Plan an incremental migration of a .NET repository to the JSdotNet application defaults: steps that each ship as one pull request, ordered by dependency, each with its proof and doc id. Use when: a gap-analysis report or a review against the defaults leaves gaps that take several steps to close."
---

# Migration planning

Turns a list of gaps into steps that each land on their own and leave the build green. Plan
and update templates: [reference.md](reference.md).

## Workflow

1. **Start from the gaps**: the `gap-analysis` report, or the deviations the server's
   `review-against-defaults` prompt listed. Each carries its doc id.
2. **Read the target** for each gap with `get_guide`, so every step names the default it
   moves toward.
3. **Describe the end state** per area: as-is, to-be, and the doc id.
4. **Cut it into steps** that each ship as one pull request, keep the build and tests
   passing, and can be stopped after without leaving the code half-moved.
5. **Order by dependency**: build policy and solution structure first, then one module or
   use case at a time, then cross-cutting concerns.
6. **Give each step its proof**: the tests that must pass before and after, and the check that
   shows the gap closed.
7. **Track progress** with the update template, and re-run `gap-analysis` at the end.

A step that needs a decision the defaults leave open is preceded by the application's own
ADR, drafted with `propose-adr`.
