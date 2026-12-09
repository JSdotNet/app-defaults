---
name: c4-components
description: "Generate the C4 component level of a .NET repository's devbook model from its .csproj graph: one component per bounded context's context.md or building block whose code folder holds a project, tags from a <C4Tags> project property, one relationship per ProjectReference between them, written to .devbook/arc42/c4/generated/components.dsl, with a report of what a person must decide. Use when: a c4-components recipe names this skill, the components fragment is missing or stale, or a project, reference, context or building block changed."
---

# C4 components from the project graph

Writes the components fragment devbook's `c4-components` procedure asks for. It reads every
`.csproj` with no build. Project properties, ownership rules and report lines are in
[reference.md](reference.md).

## Workflow

1. **Check the inputs**: each `.devbook/domain/<context>/context.md`, and each building block
   under `.devbook/arc42/building-blocks/`, that owns code names its component in `c4`
   (`<system>.<container>.<component>`) and its folders in `code`. Project facts come from the `.csproj`: `<Description>` and `<C4Tags>`.
2. **Run the level**: `dnx JSdotNet.AppDefaults.C4 --yes -- components` from the repository
   root. Add `--check` to compare without writing.
3. **Handle the exit code**: `0` done, `1` drift under `--check`, `2` a bad argument. Never
   edit `components.dsl` by hand; a change belongs in a `.csproj` or a chapter's `meta`.
4. **Report** every stderr line: projects no chapter owns, components with no description,
   chapters whose `c4` names no component, and references to missing projects. Each is a
   person's decision in a `.csproj` or a chapter's `meta`.
