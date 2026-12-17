# Generator

```meta
rating: adopted
```

The packages behind the `jsdotnet-c4` generator.

## Roslyn Workspaces

```meta
rating: adopted
type: library
version: "5.12.0"
depends-on: [".devbook/tech/shared.md#net-11", ".devbook/tech/generator.md#msbuild-workspaces"]
```

`Microsoft.CodeAnalysis.CSharp.Workspaces`: the semantic model the `code` level reads.

- **Used for** — finding the types the domain markers mark, the plain records they hold, and their references.
- **Why** — the only way to read C# types and their relations without compiling by hand.

## MSBuild Workspaces

```meta
rating: adopted
type: library
version: "5.12.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

`Microsoft.CodeAnalysis.Workspaces.MSBuild`: loads a restored solution into Roslyn.

- **Used for** — opening the `--solution` the `code` level is given.
- **Why** — pairs with Roslyn Workspaces at the same version.
