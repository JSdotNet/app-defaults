---
title: "ADR 0014: Generated C4 Model"
date: 2026-12-17
status: Accepted
tags: [c4, structurizr, devbook, architecture-documentation, aspire, csproj, domain-model, markers, jsdotnet-c4, adr]
---
# ADR 0014: Generated C4 Model

## Context

A hand-drawn container or component diagram is wrong the first time a resource, project or
aggregate changes, and nobody notices until a reader is misled. devbook keeps an app's C4
model as a Structurizr workspace in `.devbook/arc42/workspace.dsl` and runs each lower level
as a repository procedure (`c4-containers`, `c4-components`, `c4-code`) that writes a fragment
under `.devbook/arc42/c4/generated/`; the repository names the skill that does it. An app
already holds every fact those levels need: the AppHost's resources, the `.csproj` graph,
and the domain types.

## Decision

**The C4 model is a devbook workspace whose levels 2 to 4 are generated, never hand-written.**

| Level | Written by | From |
|---|---|---|
| 1 System context | A person, in `workspace.dsl` | People, external systems and the app's software system |
| 2 Containers | The `c4-containers` skill | The AppHost's resources, mapped through `aspire-map.json` |
| 3 Components | The `c4-components` skill | The `.csproj` graph and the `c4` and `code` of each context and building block |
| 4 Code | The `c4-code` skill | The types implementing the domain marker interfaces, and the plain records they hold |

The three skills are served by the `jsdotnet-app-defaults` server (prompts and `skill://`
resources) and the `app-defaults` plugin, and each runs the `jsdotnet-c4` tool through `dnx`
(`dnx JSdotNet.Generators.C4 --yes -- <level>`). The tool runs on any .NET repository with a
devbook, so its package id says only what it does; it was renamed from `JSdotNet.AppDefaults.C4` on
2026-12-17, and the command stayed `jsdotnet-c4`. Each repository recipe at
`.agents/skills/c4-<level>.md` names the skill of the same name. CI runs the components and
code levels with `--check`, which fails a pull request whose fragment is stale; the container
level, which starts the AppHost, runs with devbook's `c4-update`.

**What the app keeps for that to work:**

- **`.devbook/arc42/c4/aspire-map.json`**, hand-written: one entry per AppHost resource
  naming its `<system>.<container>`, name, description and technology, and a `drop` list for
  resources the container view leaves out ([AppHost](0002-aspire-configuration-and-infrastructure.md#apphost)).
- **`<Description>` on every production `.csproj`** but a module's `Abstractions`, one line,
  and **`<C4Tags>`** on a module's main project with its subdomain class: `Core`,
  `Supporting` or `Generic` ([Module](0003-solution-structure.md#module)).
- **One chapter per component**: each module is a bounded context whose
  `.devbook/domain/<context>/context.md` names its component in `c4`
  (`<system>.<container>.<component>`) and its source folders in `code`. A part pulled in from
  outside the repository does the same from its `.devbook/arc42/building-blocks/<slug>.md`.
- **The domain markers of `JSdotNet.Domain`**: `IAggregateRoot`, `IEntity` and `IDomainEvent`,
  which its base types carry ([Domain model](../08-crosscutting-concepts.md#domain-model)). They
  are the code level's defaults, so an app on the package passes no `--markers`. The package has
  no value-object marker: a concrete `record` or `record struct` with no marker that an aggregate
  or entity holds is drawn as a value object. The tool matches by name, so an app's own markers of
  the same names, `IValueObject` included, work too; one with other names passes `--markers`.
- **`domain/` aliases**: every aggregate root, entity and value object is named in a
  `.devbook/domain/` chapter's `aliases`, or the `c4-code` report lists it.

A report line from a skill is a person's decision in one of these inputs, never an edit to a
generated file.

## Consequences

### Positive

- The container, component and code views match the code on every run, and CI says when
  they do not.
- The facts live where developers already keep them: the AppHost, the project file, the type.
- Each report names the missing description, mapping or alias, so the model gains meaning
  instead of guesses.

### Negative

- `aspire-map.json`, `<Description>`, `<C4Tags>` and the markers are upkeep a hand-drawn
  model skips.
- `c4-containers` starts an isolated AppHost instance, and `c4-code` needs a restored
  solution, so both run on a machine with the full SDK and Aspire CLI.
- Any concrete unmarked record an aggregate holds counts as a value object, a DTO-like one
  included, and an unmarked record nothing holds appears in no diagram.
- An app that declares its own marker interfaces keeps empty types whose only reader besides the
  code level is the reader of the domain model.

## References

- [JSdotNet.Generators.C4](../../../src/JSdotNet.Generators.C4/README.md)
- [c4-containers](../../../plugins/app-defaults/skills/c4-containers/SKILL.md),
  [c4-components](../../../plugins/app-defaults/skills/c4-components/SKILL.md),
  [c4-code](../../../plugins/app-defaults/skills/c4-code/SKILL.md)
- [The C4 model](https://c4model.com/), [Structurizr DSL](https://docs.structurizr.com/dsl)
- [workspace.dsl](../workspace.dsl), the seed
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0003: Solution Structure
- ADR 0013: Agent-Ready Repository
