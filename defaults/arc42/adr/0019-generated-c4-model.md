---
title: "ADR 0019: Generated C4 Model"
date: 2026-12-24
status: Accepted
tags: [c4, structurizr, devbook, architecture-documentation, aspire, csproj, domain-model, markers, jsdotnet-c4, adr]
---
# ADR 0019: Generated C4 Model

The C4 model is a devbook workspace in which a person writes only the system context; the containers,
components and code levels are generated from the code.

## Why

- A hand-drawn container or component diagram is wrong the first time a resource, project or aggregate
  changes, and nobody notices until a reader is misled.
- An app already holds the facts those levels need: the AppHost's resources, the `.csproj` graph and the
  domain types.
- CI can compare a generated view with the code and say when they differ.

## Rejected

| Alternative | Why it lost |
|---|---|
| Diagrams drawn by hand | They drift from the code without a warning |
| A context level that is generated too | People and external systems are not in the code |

## Consequences

- `aspire-map.json`, `<Description>`, `<C4Tags>` and the markers are upkeep a hand-drawn
  model skips.
- `c4-containers` starts an isolated AppHost instance, and `c4-code` needs a restored
  solution, so both run on a machine with the full SDK and Aspire CLI.
- Any concrete unmarked record an aggregate holds counts as a value object, a DTO-like one
  included, and an unmarked record nothing holds appears in no diagram.
- An app that declares its own marker interfaces keeps empty types whose only reader besides the
  code level is the reader of the domain model.

## How to apply

| Level | Written by | From |
|---|---|---|
| 1 System context | A person, in `workspace.dsl` | People, external systems and the app's software system |
| 2 Containers | The `c4-containers` skill | The AppHost's resources, mapped through `aspire-map.json` |
| 3 Components | The `c4-components` skill | The `.csproj` graph and the `c4` and `code` of each context and building block |
| 4 Code | The `c4-code` skill | The types implementing the domain marker interfaces, and the plain records they hold |

The three skills are served by the `jsdotnet-app-defaults` server (prompts and `skill://`
resources) and the `app-defaults` plugin, and each runs the `jsdotnet-c4` tool through `dnx`
(`dnx JSdotNet.Generators.C4 --yes -- <level>`). The tool runs on any .NET repository with a
devbook, so its package id says only what it does; it was renamed from `JSdotNet.AppDefaults.C4`
on 2026-12-17, and the command stayed `jsdotnet-c4`. Each repository recipe at
`.agents/skills/c4-<level>.md` names the skill of the same name. CI runs the components and
code levels with `--check`, which fails a pull request whose fragment is stale; the container
level, which starts the AppHost, runs with devbook's `c4-update`.

What an app writes down for the generator, its container map included, is in
[Building Block: C4 Generator](../building-blocks/c4-generator.md).

### Further reading

- [JSdotNet.Generators.C4](../../../src/JSdotNet.Generators.C4/README.md)
- [c4-containers](../../../plugins/app-defaults/skills/c4-containers/SKILL.md), [c4-components](../../../plugins/app-defaults/skills/c4-components/SKILL.md), [c4-code](../../../plugins/app-defaults/skills/c4-code/SKILL.md)
- [The C4 model](https://c4model.com/), [Structurizr DSL](https://docs.structurizr.com/dsl)
- [workspace.dsl](../workspace.dsl), the seed
