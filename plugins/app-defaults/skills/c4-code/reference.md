# C4 code reference

## What it finds

A concrete class or struct is marked when it implements an interface of a marker's name, or
derives from a base class of that name or that name without its leading `I` (`IEntity` or
`Entity`). The first role in marker order wins, so a root that is also an entity is a root. A
type named for a marker is the marker itself, and an abstract class is a base: both are
skipped. Generic arity and namespace are ignored.

A concrete `record` or `record struct` in the solution's source with no marker is a value object
where an aggregate holds it: through a public property or field of a root, an entity or another
value object in it. One that nothing holds is neither drawn nor reported.

A root belongs to the component a context's `context.md` or a building block names in `c4`,
three parts `<system>.<container>.<component>`, when that chapter's `code` folder holds its
source file; the
longest such folder wins.

## What it writes

Under `c4/generated/` in the architecture folder: `.devbook/architecture/` when the repository has it,
`.devbook/arc42/` otherwise. The building blocks are read from that same folder.

| File | Content |
|---|---|
| `code/<component>.mmd` | A Mermaid `classDiagram`: each root of the component, with the entities and value objects it holds through a public property or field, and theirs in turn. A collection or array at any depth is `many`. An entity is held by composition (`*--`), a value object by association (`-->`), each labelled by the member. Another root is a boundary and is not entered; domain events are found but not drawn |
| `code.dsl` | One `image <component> <component-with-dashes>-code { mermaid code/<component>.mmd }` per diagram; `workspace.dsl` includes it inside `views` |

Each box lists the public properties, fields and ordinary methods of the type and of its base
classes in the solution, up to a marker's own base. A nested type is drawn as `Outer_Inner`,
and a second type of one name in a diagram as `Name_2`. A run removes a `code/*.mmd` no
component produces any more. Output is LF and byte-stable for the same code.

## Options

| Option | Meaning |
|---|---|
| `--solution` | A `.sln`, `.slnx` or `.csproj`, restored first; required |
| `--markers` | Four names in role order: root, entity, value object, domain event |
| `--root` | The repository root holding `.devbook/`; default the current folder |
| `--check` | Write nothing; print each file that would change as `code: drift: <path>` and exit `1` |

## Report lines

Prefixed `code:` on stderr, sorted; none changes the exit code.

| Line | Person's fix |
|---|---|
| `no-alias:` | Add the class name to a `domain/` chapter's `aliases`, or rename the type |
| `no-domain:` | `domain/` is not adopted, so no name was checked |
| `unmapped:` | Add the root's folder to its context's `code` |
| `no-component:`, `several-components:` | Make the block's `c4` name exactly one component |
| `name-collision:` | Two types of one name in one diagram; rename one if it confuses readers |
| `load:` | Restore the solution, or fix the project that does not load |
