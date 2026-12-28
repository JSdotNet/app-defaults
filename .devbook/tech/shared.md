# Shared

```meta
rating: adopted
```

The platform and formats every block of this repository builds on.

## .NET 11

```meta
rating: adopted
type: runtime
version: "11.0.100"
depends-on: [".devbook/tech/shared.md#c"]
related: [".devbook/architecture/09-architecture-decisions.md"]
```

The SDK pinned in `global.json` with `latestFeature` roll-forward; every project targets `net11.0`.

- **Used for** — building, testing and packing every project, and running the tools with `dnx`.
- **Why** — the defaults' own platform choice, [ADR 0001](../../defaults/arc42/adr/0001-platform-and-build.md).

## C#

```meta
rating: adopted
type: language
version: "15"
```

The language of every project and of the scripts in `scripts/`.

- **Used for** — all code here.
- **Why** — follows the SDK, [ADR 0001](../../defaults/arc42/adr/0001-platform-and-build.md).

## Model Context Protocol

```meta
rating: adopted
type: protocol
```

The protocol the server speaks to agent hosts, over stdio.

- **Used for** — the tools, resources, prompts and skills the server exposes.
- **Why** — the one surface every supported agent host reads, [ADR 0016](../../defaults/arc42/adr/0016-setting-up-mcp.md).

## Structurizr DSL

```meta
rating: adopted
type: format
```

The C4 model format devbook reads, written by the generator and by `.devbook/architecture/workspace.dsl`.

- **Used for** — the generator's output and this repository's own C4 model.
- **Why** — devbook's workspace format, [ADR 0019](../../defaults/arc42/adr/0019-generated-c4-model.md).
