# Tooling

```meta
rating: adopted
```

Tests, CI, versioning and the AI hosts this repository is developed with.

## xUnit v3

```meta
rating: adopted
type: framework
version: "4.0.0"
depends-on: [".devbook/tech/tooling.md#microsoft-testing-platform"]
```

The test framework of every project under `tests/`.

- **Used for** — unit and catalog tests of the server, the generator, the integration and the domain packages.
- **Why** — the defaults' test stack, [ADR 0014](../../defaults/arc42/adr/0014-testing.md).

## Microsoft Testing Platform

```meta
rating: adopted
type: platform
depends-on: [".devbook/tech/shared.md#net-11"]
```

The test runner `global.json` selects for `dotnet test`.

- **Used for** — running the suites locally and in `pr-check.yml`.
- **Why** — [ADR 0014](../../defaults/arc42/adr/0014-testing.md).

## Microsoft.Testing.Extensions.CodeCoverage

```meta
rating: adopted
type: tool
version: "18.12.0"
depends-on: [".devbook/tech/tooling.md#microsoft-testing-platform"]
```

Code coverage on the testing platform, configured by `codecoverage.settings.xml`.

- **Used for** — the line coverage a pull request reports; no build fails on it.
- **Why** — [ADR 0014](../../defaults/arc42/adr/0014-testing.md).

## GitHub Actions

```meta
rating: adopted
type: service
```

CI: `pr-check.yml`, `template-check.yml`, `auto-merge.yml`, `publish-nuget.yml` and `devbook-meta.yml`.

- **Used for** — the pull request gate, merging green pull requests and publishing the packages.
- **Why** — the repository lives on GitHub.

## GitVersion

```meta
rating: adopted
type: tool
```

Derives each package's version from the git history, per `GitVersion.yml`.

- **Used for** — versioning the packages `publish-nuget.yml` pushes.
- **Why** — no version is edited by hand.

## Claude Code

```meta
rating: adopted
type: tool
depends-on: [".devbook/tech/shared.md#model-context-protocol"]
```

The agent host most changes here are made in.

- **Used for** — the host `CLAUDE.md`, `.claude/rules/` and `.mcp.json` are written for.
- **Why** — loads the plugin, the rules and this repository's own server from source.

## GitHub Copilot

```meta
rating: adopted
type: tool
depends-on: [".devbook/tech/shared.md#model-context-protocol"]
```

The second agent host, configured by `.github/copilot-instructions.md`, `.github/instructions/` and `.github/github-app.yml`.

- **Used for** — the host every instruction file is wrapped for beside Claude Code.
- **Why** — the defaults support both hosts, [Instruction-File Setup](../../defaults/ai/copilot-instruction-file-setup.md).
