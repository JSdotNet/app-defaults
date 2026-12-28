# Aspire config source

This folder makes the repository an [Aspire 17 configuration source](https://aspire.dev/extensibility/config-sources/):
`aspire new` and `aspire init` offer the JSdotNet golden-setup template, the shared hosting
integration and the defaults skills to every new app (ADR 0003).

## Use it

```powershell
$env:ASPIRE_INIT_SOURCE_URL = 'https://github.com/JSdotNet/app-defaults.git'
$env:ASPIRE_INIT_SOURCE_PATH = 'aspire/aspire.config.json'
$env:ASPIRE_INIT_SOURCE_README_URL = 'https://github.com/JSdotNet/app-defaults/blob/main/aspire/README.md'
aspire new
```

Accept the source when the CLI asks, then pick **JSdotNet app defaults** in the template picker.
Only the interactive picker lists a source's templates; `--non-interactive` accepts no template
name from it. Without the source, or in a script, run the template directly:

```powershell
aspire new --template-repository https://github.com/JSdotNet/app-defaults --template-path aspire/templates
```

`aspire update --use-config-source` binds an existing app to the source. `aspire agent init`
then registers the defaults skills in the agent's own plugin settings (`.claude/settings.json`,
`.github/copilot/settings.json`); it also installs Aspire's telemetry hooks for Copilot and
Claude Code at user level (`~/.copilot/hooks/aspire-telemetry.json`, `~/.claude/settings.json`),
even with `--scope project`. `aspire add` finds the shared hosting integration; with
`--non-interactive`, name it exactly: `aspire add JSdotNet.Aspire.Hosting`.
`aspire update --config-source` refreshes an app that accepted the source; setting
`configSource.optOut` to `true` in the app's `aspire.config.json` opts it out.

## What it supplies

| Section | Points at | Gives an app |
|---|---|---|
| `templateSources` | [templates/app-defaults/](templates/app-defaults/) | The golden setup, see below |
| `integrationSources` | `JSdotNet.Aspire.Hosting` on nuget.org, built from [integrations/](integrations/JSdotNet.Aspire.Hosting/) | `AddSqlServerDatabase`, `AddPostgresDatabase`, `AddMonitoring`, `WithHealthCheck` |
| `skillSources` | The `app-defaults` plugin in this repository's marketplace ([.claude-plugin/marketplace.json](../.claude-plugin/marketplace.json)) | The defaults skills for Claude Code, Copilot, OpenCode and Codex |

The template (`dotnet new` short name `jsdotnet-app`) scaffolds, for `-n Contoso.Orders`:

```text
Contoso.Orders/
├── src/
│   ├── Aspire/Contoso.Orders.AppHost/         # Microsoft.NET.Sdk, AddDotnetProject, SQL Server
│   ├── Aspire/Contoso.Orders.ServiceDefaults/
│   ├── Core/Contoso.Orders.Core/              # references the JSdotNet packages, Handlers included
│   └── Orders/                                # module name = last segment of the app name
│       ├── Contoso.Orders/                    # OrdersModule.cs and the sample area
│       │   ├── Storage/                       # EF Core: DbContext and unit of work
│       │   └── Items/                         # Commands/ and Queries/, a file per use case, and the ports
│       │       ├── Domain/
│       │       └── Storage/                   # EF Core: mapping, repository, reads
│       ├── Contoso.Orders.Contracts/          # spec interfaces; commands other code sends
│       └── Contoso.Orders.Api/                # Program.cs and the route group
├── tests/                                     # UnitTests, IntegrationTests, ArchitectureTests
├── .editorconfig  .mcp.json (dnx)  AGENTS.md  CLAUDE.md  .github/copilot-instructions.md
├── Directory.Build.props  Directory.Packages.props  global.json  aspire.config.json
└── Contoso.Orders.slnx
```

It targets .NET 11 with warnings as errors (ADR 0001). The database is SQL Server because its
EF Core 11 provider is GA; an app that chooses another database changes the provider packages,
`AddSqlServerDbContext` in `Program.cs` and the AppHost resource, and records the choice in its
own ADR (ADR 0005).

- **AppHost** — calls `AddDefaultsSqlServer` and `WithDefaultsHealthCheck` from
  `JSdotNet.AppDefaults.Hosting`, the integration's id before it became `JSdotNet.Aspire.Hosting`,
  pinned in `Directory.Packages.props`. When published it adds
  Application Insights and passes its connection string to the Api; ServiceDefaults turns the
  Azure Monitor exporter on only when that string is set (ADR 0012).
- **`nuget.config`** — nuget.org only, with `minPublishAgeHours="72"` for every package but our own `JSdotNet.*` (ADR 0002).
- **Sample use cases** — `CreateItem`, `GetItemById` and `RenameItem`, each one file (ADR 0004).
  `Item.Version` is the concurrency token: `RenameItem` (`POST /{module}/items/rename`) takes the
  version the client read, the aggregate increments it, and a stale version or a
  `DbUpdateConcurrencyException` becomes a 409 Problem Details (ADR 0005).
- **Named rules** — `ItemRules.NameIsRequiredAndBounded` is a `Guard<string>` from
  `JSdotNet.Domain` that `Item.Create` and `Item.Rename` enforce, and that both commands ask
  first through `[Rule<T>]`, so the pipeline refuses a bad name with the same code before
  anything loads. Its id is the error code; `[ProofFact]` tests from `JSdotNet.Domain.Testing`
  prove it at the aggregate and at each command, with a `RuleCoverageGate` failing on any rule or
  adapter left unproved ([chapter 08](../defaults/arc42/08-crosscutting-concepts.md#rules-and-results)).
  The stale-version check stays a 409 conflict, not a rule: it is a race between writers, not an
  invariant of the item.
- **Module name in ids** — a rule id's first part, and the Aspire resource names
  (`{module}-db`, `{module}-api`), are the module name in kebab case, the shape `JSDOM001` and
  Aspire accept: capitals are split and underscores become hyphens, so `Acme.Order_Management`
  and `Acme.OrderManagement` both give `order-management`, and `Acme.HRPortal` gives
  `hr-portal`. Routes, the schema and the meter keep the lower-cased name.
- **Handler pipeline** — `Core` references `JSdotNet.Handlers`, the
  [Handler Pipeline](../defaults/arc42/building-blocks/handler-pipeline.md) block. The sample uses no
  `AddEventHandlers` and no outbox, because it raises no event. The architecture tests check
  that every handler is wrapped in it, in order.
- **Security** — `ApiSecurity.cs` closes every endpoint to a caller without a valid token and limits
  each user to 100 requests a minute; only `/health` and `/alive` are anonymous, on a limit of their
  own (ADR 0011). The OpenAPI document needs a token too. The app chooses its identity provider and
  sets `Authentication:Schemes:Bearer:Authority` and `ValidAudiences`; until then every token is
  refused. For a local token without a provider, run `dotnet user-jwts create` in the Api project.
- **Left to the app.** The defaults ask for these and the template has none yet: the `MigrationRunner`
  with a first migration (ADR 0005), so a scaffolded app has no schema until one is added; Scalar
  (ADR 0009); Azure Container Apps (07 Deployment View); alert rules (ADR 0012); change notices (ADR 0008); an
  identity provider, and named policies and audit records on its writes (ADR 0011); an
  E2E project (ADR 0014); and the workflows of the
  [pipeline](../defaults/arc42/building-blocks/ci-cd-pipeline.md).
- **Lock files are not shipped.** The template excludes `packages.lock.json`; the app's first
  `dotnet restore` writes one per project from the template's exact pins, and the app commits
  them with its first change, after which CI restores with `--locked-mode`. Shipping them would
  make every pin change here a lock-file regeneration nothing in this repository checks.

## How the template is checked

The template is not in `JSdotNet.AppDefaults.slnx`, so `pr-check.yml` never builds it.
[template-check.yml](../.github/workflows/template-check.yml) does: it installs the template from
the checkout, scaffolds `Contoso.Orders` outside it, builds that app with the NuGet audit on and
warnings as errors, and runs its unit, architecture and SQL Server integration tests. It runs:

- on a pull request to `main` that changes `aspire/templates/` or the workflow itself;
- every day at 05:17 UTC, because a new advisory breaks the template without a commit;
- by hand, from the Actions tab.

The workflow does not start the AppHost; after changing the AppHost or its packages, start a
scaffolded app by hand with Docker running.

## Trust and pinning

Owned by the JSdotNet maintainers; changes land through reviewed pull requests to `main`
(AGENTS.md). Templates and plugins run code on a developer's machine, so accept the source only
from this repository. The sources follow `main` rather than a commit pin, because a file cannot
pin the commit that contains it; pin `ASPIRE_INIT_SOURCE_REF` to a reviewed commit to freeze
what a team receives. The integration package is versioned by GitVersion and published by the
`publish-nuget` workflow.
