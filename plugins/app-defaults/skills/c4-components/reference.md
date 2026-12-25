# C4 components reference

## Architecture folder

`.devbook/architecture/` when the repository has it, `.devbook/arc42/` otherwise. The tool picks it on
every run and never reads or writes both; `building-blocks/` and `c4/generated/` below are inside it.

## Project properties

```xml
<PropertyGroup>
  <Description>Takes orders and tracks them until they ship.</Description>
  <C4Tags>Core</C4Tags>
</PropertyGroup>
```

| Property | Becomes |
|---|---|
| `<Description>` | The component's description, from the first of its projects, in path order, that has one |
| `<C4Tags>` | The component's tags, comma-separated, from the describing project, else the first project with any. `Core`, `Supporting` or `Generic` marks a bounded context's subdomain |

Every component's technology is `.NET`.

## Ownership

- A context's `context.md` or a building block owns the projects under its `code` folders; the longest matching folder
  wins, and `.` is the repository root.
- Its component is the first identifier in `c4`, titled by the chapter's `#` heading.
- `bin`, `obj`, `.git`, `.vs`, `.claude`, `node_modules`, `TestResults`, `_meta`, a
  `packages/` folder holding no project, and any folder holding its own `.git` are skipped.

## What it writes

`c4/generated/components.dsl`: one `!element <system>.<container> { … }` per container holding its
components in identifier order, then one `"References"` relationship per project reference
between two components. `workspace.dsl` includes it after the containers it reopens. Output
is LF and byte-stable for the same projects.

## Options

| Option | Meaning |
|---|---|
| `--blocks <folder>` | The building blocks folder; default `building-blocks/` in the architecture folder |
| `--domain <folder>` | Where every `context.md` is read, at any depth; default `.devbook/domain` |
| `--output`, `--root` | Override the output file, the repository root |
| `--check` | Write nothing; exit `1` when the committed file differs |

## Report lines

Prefixed `components:` on stderr; none changes the exit code.

| Line | Person's fix |
|---|---|
| `project `p` sits in no building block's or context's `code` folder` | Add its folder to a context's or block's `code`, or accept it as outside the model (tests) |
| `component `s.c.x` has no description` | Give one of its projects a `<Description>` |
| `… its `c4` names `…`, not a component` | Make the block's first `c4` entry three parts |
| `… which another block already names` | Give each block its own component |
| `sits in the `code` of both …` | Make one block's folder more specific |
| `references `…`, which is no project in the repository` | Fix or remove the `ProjectReference` |
