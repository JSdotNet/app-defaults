# Domain

```meta
rating: adopted
```

The packages behind the `JSdotNet.Results`, `JSdotNet.Domain`, `JSdotNet.Validation`,
`JSdotNet.Handlers` and `JSdotNet.UnitOfWork` libraries.

## Roslyn Compiler

```meta
rating: adopted
type: library
version: "5.12.0"
depends-on: [".devbook/tech/shared.md#c"]
```

`Microsoft.CodeAnalysis.CSharp`: the compiler API the analyzers and the `RuleCatalog` generator build on.

- **Used for** — the `JSRES` and `JSDOM` analyzers and the generator, and the compilations their tests run.
- **Why** — an analyzer built on a newer Roslyn than the compiler that loads it fails to load. The
  package stays at or below the version of the SDK `global.json` pins.

## Microsoft.Extensions.Validation

```meta
rating: adopted
type: library
version: "11.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

The platform's validation of forms and commands.

- **Used for** — `JSdotNet.Validation`, which puts a named rule on a form or command member.
- **Why** — the defaults validate commands and forms with it,
  [ADR 0007](../../defaults/arc42/adr/0007-application-layer.md).

## Blazor Forms

```meta
rating: adopted
type: library
version: "11.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

`Microsoft.AspNetCore.Components.Forms`: the `EditContext` of a Blazor form.

- **Used for** — `JSdotNet.Validation.Blazor`, which shows a rule's error at its field.
- **Why** — the defaults' UI framework for components, [ADR 0010](../../defaults/arc42/adr/0010-frontend.md).

## Entity Framework Core

```meta
rating: candidate
type: library
version: "11.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

`Microsoft.EntityFrameworkCore.Relational`, with `Microsoft.EntityFrameworkCore.Sqlite` in the tests.

- **Used for** — `JSdotNet.UnitOfWork`: the transaction modules in one database share, and the read-only
  `DbContext` a query reads through.
- **Why** — the defaults' data access, [ADR 0005](../../defaults/arc42/adr/0005-persistence.md).

## xUnit v3 Extensibility

```meta
rating: adopted
type: library
version: "4.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
related: [".devbook/tech/tooling.md#xunit-v3"]
```

`xunit.v3.extensibility.core`: the discovery and execution seams of xUnit v3.

- **Used for** — the `[ProofFact]` attribute and its test cases in `JSdotNet.Domain.Testing`.
- **Why** — a library that extends xUnit takes this package, since `xunit.v3` makes a test project.
  It moves with the `xunit.v3` version.
