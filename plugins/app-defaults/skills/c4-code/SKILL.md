---
name: c4-code
description: "Generate the C4 code level of a .NET repository's devbook model from its domain abstractions: load the solution with Roslyn, find the types that implement or derive from the marker types (JSdotNet.Domain's IAggregateRoot, IEntity and IDomainEvent by default, configurable), write one Mermaid class diagram per component and code.dsl under .devbook/arc42/c4/generated/, and report types with no domain/ alias. Use when: a c4-code recipe names this skill, the code fragment is missing or stale, or an aggregate, entity or value object changed."
---

# C4 code from the domain types

Writes the code fragment devbook's `c4-code` procedure asks for: one class diagram per
component and the image views that show them. Marker rules, outputs and report lines are in
[reference.md](reference.md).

## Workflow

1. **Pick the markers**: the repository's own aggregate-root, entity, value-object and
   domain-event abstractions, in that order. The defaults, `IAggregateRoot`, `IEntity`,
   `IValueObject` and `IDomainEvent`, match `JSdotNet.Domain`'s markers, so a repository on that
   package passes no `--markers`; one with other names does. The package has no `IValueObject`: a
   record with no marker that an aggregate or entity holds is drawn as a value object.
   With no marker types at all, write nothing and report that this level has no source.
2. **Restore the solution**: `dotnet restore <solution>`. An unrestored project loads
   without its references, and the run stops rather than drawing a partial model.
3. **Run the level** from the repository root:
   `dnx JSdotNet.Generators.C4 --yes -- code --solution <solution> [--markers <root>,<entity>,<value>,<event>]`.
   Add `--check` to compare without writing.
4. **Handle the exit code**: `0` done, `1` drift under `--check`, `2` a bad argument, `3` a
   project did not load (the `code: load:` lines say which); nothing was written on `3`.
   Never edit a generated file by hand.
5. **Report** every stderr line: types no `domain/` chapter carries in `aliases`, roots in no
   context's or building block's `code` folder, chapters naming no component or several, and name
   collisions. Each is a person's decision in `domain/` or a chapter's `meta`.
