---
name: c4-components
description: "Generate the C4 component level of a .NET repository's devbook model from its .csproj graph, and report what a person must decide. Use when: a c4-components recipe names this skill, components.dsl is missing or stale, or a project, context or building block changed."
---

# C4 components from the project graph

Writes the components fragment devbook's `c4-components` procedure asks for. It reads every
`.csproj` with no build. Project properties, ownership rules and report lines are in
[reference.md](reference.md).

## Workflow

1. **Check the inputs**: each `.devbook/domain/<context>/context.md`, and each building block
   under `building-blocks/` in the [architecture folder](reference.md#architecture-folder)
   (`.devbook/architecture/`, else `.devbook/arc42/`), that owns code names its component in `c4`
   (`<system>.<container>.<component>`) and its folders in `code`. Project facts come from the `.csproj`: `<Description>` and `<C4Tags>`.
2. **Run the level**: `dnx JSdotNet.Generators.C4 --yes -- components` from the repository
   root. Add `--check` to compare without writing.
3. **Handle the exit code**: `0` done, `1` drift under `--check`, `2` a bad argument. Never
   edit `components.dsl` by hand; a change belongs in a `.csproj` or a chapter's `meta`.
4. **Report** every stderr line: projects no chapter owns, components with no description,
   chapters whose `c4` names no component, and references to missing projects. Each is a
   person's decision in a `.csproj` or a chapter's `meta`.
