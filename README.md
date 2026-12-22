# JSdotNet App Defaults

The default setup for a new JSdotNet .NET application: one golden setup, with one answer per
concern and no alternatives listed. The decisions live in [defaults/](defaults/) as ADRs and
arc42 chapters a project's `.devbook/` links to instead of copying. The `jsdotnet-app-defaults`
MCP server serves them to agents, and [aspire/](aspire/) publishes them as an Aspire 17 config
source, so `aspire new` scaffolds an app that already follows them.

> Credits: this project builds on the original HexMaster Design Guidelines work by Eduard
> Keilholz ([nikneem/hexmaster-design-guidelines](https://github.com/nikneem/hexmaster-design-guidelines))
> and contributors.

## The golden setup

| Concern | Default | ADR |
|---|---|---|
| Runtime | The newest GA .NET release, STS included (today .NET 11, C# 15); `global.json` pinned with `latestFeature`; no preview features | [0001](defaults/arc42/adr/0001-platform-and-build.md) |
| Build and packages | `Directory.Build.props` with `TreatWarningsAsErrors` always on and CS8509 an error; Central Package Management with lock files, transitive pinning and a minimum publish age; scripts in PowerShell 7 or as C# file-based apps | [0001](defaults/arc42/adr/0001-platform-and-build.md), [0002](defaults/arc42/adr/0002-package-management.md), [0015](defaults/arc42/adr/0015-scripts.md) |
| Orchestration | Aspire, mandatory: a `Microsoft.NET.Sdk` AppHost with `Aspire.Hosting.Dotnet` and `AddDotnetProject`, started with `aspire run`; this repository is the Aspire config source | [0003](defaults/arc42/adr/0003-aspire-configuration-and-infrastructure.md) |
| Configuration and infrastructure | Aspire parameters and secrets per environment; the AppHost is the infrastructure code, `aspire publish` generates it and `aspire deploy` applies it | [0003](defaults/arc42/adr/0003-aspire-configuration-and-infrastructure.md) |
| Solution shape | Modular monolith with one file per use case; a small app has one module; storage inside the module, other code through `{Module}.Contracts`; tests under root `tests/` | [0004](defaults/arc42/adr/0004-solution-structure.md) |
| Observability and resilience | OpenTelemetry and the standard resilience handler from ServiceDefaults; the Aspire dashboard locally and Azure Monitor alerts once deployed; `[LoggerMessage]` logging | [0012](defaults/arc42/adr/0012-observability.md), [0013](defaults/arc42/adr/0013-resilience.md) |
| Persistence and messaging | EF Core, database chosen per app in its own ADR; a concurrency token on every aggregate; a command handler that saves its unit of work in one transaction, with its domain events handled inside it; queries project through a read port; an outbox only for a `[Durable]` handler; a broker, if any, chosen per app; change notices to the screens after the commit | [0005](defaults/arc42/adr/0005-persistence.md), [0008](defaults/arc42/adr/0008-messaging.md) |
| Application flow | Hand-rolled CQRS handlers (no mediator) returning a `Result<T>` union, each in one pipeline: tracing, validation, errors, unit of work, events | [0007](defaults/arc42/adr/0007-application-layer.md) |
| Domain model | `JSdotNet.Results` and `JSdotNet.Domain`: `Result`, `AggregateRoot<TId>`/`Entity<TId>` and the domain markers, named `Guard`/`Effect` rules, each proved by a `[ProofFact]` knockout test | [0006](defaults/arc42/adr/0006-domain-layer.md), [0014](defaults/arc42/adr/0014-testing.md) |
| HTTP API | Minimal APIs mapped in each use case's file, native OpenAPI and Scalar; validation in the handler pipeline; Problem Details for every error | [0009](defaults/arc42/adr/0009-http-api.md) |
| Security | External OIDC identity provider, full JWT validation, zero-trust authorization policies | [0011](defaults/arc42/adr/0011-security.md) |
| Frontend | Its own app under `src/App/`, an Aspire resource, a typed client over each module's `.Contracts`, the project's design tokens as CSS variables; Blazor components in one Razor Class Library, hosted by a Blazor Web App and by .NET MAUI Blazor Hybrid for desktop and phone | [0010](defaults/arc42/adr/0010-frontend.md) |
| Tests | xUnit v3 on Microsoft Testing Platform with NSubstitute and Bogus; integration tests on `WebApplicationFactory` with throwaway containers; Playwright E2E in C# through `Aspire.Hosting.Testing` | [0014](defaults/arc42/adr/0014-testing.md) |
| MCP in an app | C# SDK 2.x, stateless Streamable HTTP in the Api host, its own skill, OAuth 2.1 with agent and user identities checked on every call, audited | [0016](defaults/arc42/adr/0016-setting-up-mcp.md) |
| Agents in an app | Microsoft Agent Framework on `Microsoft.Extensions.AI`, models from Foundry behind one adapter, tools only from the app's own MCP tools or handlers | [0017](defaults/arc42/adr/0017-agents-in-applications.md) |
| Agent-ready repository | One `AGENTS.md` wrapped per host, path-scoped rules, Aspire skills CLI first, this server through `dnx` | [Instruction-File Setup](defaults/ai/copilot-instruction-file-setup.md) |

The arc42 chapters around the ADRs — [constraints](defaults/arc42/02-constraints.md),
[solution strategy](defaults/arc42/04-solution-strategy.md),
[building blocks](defaults/arc42/05-building-block-view.md),
[deployment](defaults/arc42/07-deployment-view.md) and
[crosscutting concepts](defaults/arc42/08-crosscutting-concepts.md) — the
[technology ratings](defaults/tech/technology-graph.md) (adopted, reviewing or hold) fill in the detail.
The ADR index is in
[09 Architecture Decisions](defaults/arc42/09-architecture-decisions.md).

## Use it from a project

**The MCP server.** `dnx` (in the .NET SDK) runs the `JSdotNet.AppDefaults.Mcp` package
without a global install; [Install the server](#install-the-server) registers it per host. It
serves the tools `list_guides`, `search_guides` and `get_guide`, every document as a
`defaults://` resource, the prompts `new-app`, `review-against-defaults` and `propose-adr`, and
the C4 skills `c4-containers`, `c4-components` and `c4-code` as prompts and `skill://` resources.

**The agent plugin.** [plugins/app-defaults](plugins/app-defaults/README.md) ships the server's
own skill, `jsdotnet-app-defaults`, beside `gap-analysis`, `migration-planning`,
`feedback-loop`, `test-server`, and the three C4 skills that run
the [`jsdotnet-c4`](src/JSdotNet.Generators.C4/README.md) generators. Claude Code and GitHub
Copilot CLI both install it from this repository's marketplace:
`app-defaults@jsdotnet-app-defaults`.

**The Aspire config source.** Point the Aspire CLI at this repository and `aspire new`,
`aspire agent init` and `aspire add` offer the golden-setup template, the shared hosting
integration and the defaults skills:

```powershell
$env:ASPIRE_INIT_SOURCE_URL = 'https://github.com/JSdotNet/app-defaults.git'
$env:ASPIRE_INIT_SOURCE_PATH = 'aspire/aspire.config.json'
$env:ASPIRE_INIT_SOURCE_README_URL = 'https://github.com/JSdotNet/app-defaults/blob/main/aspire/README.md'
```

The source follows `main`; set `ASPIRE_INIT_SOURCE_REF` to a reviewed commit id to pin it.
[aspire/README.md](aspire/README.md) says what accepting the source changes and how to opt out.

**From a devbook project.** A decision the organization already records is linked, not
copied. In the project's `.devbook/arc42/09-architecture-decisions.md`, link these ADRs and
record only the app's own decisions — its database, broker, identity provider and frontend
framework — as its own ADRs:

```markdown
## Organization defaults

This application follows the JSdotNet app defaults at commit `<sha>`:
[ADRs 0001–0013](https://github.com/JSdotNet/app-defaults/tree/<sha>/defaults/arc42/adr).
Deviations are recorded below as this application's own ADRs.
```

Its other arc42 chapters link the matching `defaults/arc42/` chapter the same way. How to adopt
devbook itself is the [devbook](https://github.com/JSdotNet/devbook) repository's to say.

## Install the server

How to register the `jsdotnet-app-defaults` MCP server, and the `app-defaults` agent plugin, in
each host.

### Requirements

- The .NET 11 SDK, which carries `dnx`. `dnx` downloads and runs the `JSdotNet.AppDefaults.Mcp`
  package on demand, so nothing is installed globally.
- Network access to nuget.org (the package) and GitHub (the documents, read from `main`).
  Set `GITHUB_TOKEN` to raise the GitHub rate limit.

Keep the server id exactly `jsdotnet-app-defaults`: the plugin's skills and `AGENTS.md` files
refer to it by name.

### Claude Code

Per project, commit a `.mcp.json` at the repository root:

```json
{
  "mcpServers": {
    "jsdotnet-app-defaults": {
      "type": "stdio",
      "command": "dnx",
      "args": ["JSdotNet.AppDefaults.Mcp", "--yes"]
    }
  }
}
```

For every project on the machine, register it at user level instead:

```powershell
claude mcp add -s user jsdotnet-app-defaults -- dnx JSdotNet.AppDefaults.Mcp --yes
```

A server in a project's `.mcp.json` overrides a user-level one with the same id, and Claude Code
asks to approve it the first time `claude` starts in that project. Verify with
`claude mcp get jsdotnet-app-defaults` or `/mcp` in a new session.

**Plugin.** Add this repository as a marketplace and install the plugin:

```text
/plugin marketplace add JSdotNet/app-defaults
/plugin install app-defaults@jsdotnet-app-defaults
```

### GitHub Copilot CLI

Copilot CLI reads the same project `.mcp.json` shown above once the project folder is trusted:
start `copilot` in the folder and trust it when asked. To add the server for every project:

```powershell
copilot mcp add jsdotnet-app-defaults -- dnx JSdotNet.AppDefaults.Mcp --yes
```

Verify with `copilot mcp get jsdotnet-app-defaults`, or `/mcp show jsdotnet-app-defaults` in a
session.

**Plugin.** Copilot reads the plugin's `.github/plugin/plugin.json` manifest from the same
marketplace:

```powershell
copilot plugin marketplace add JSdotNet/app-defaults
```

```powershell
copilot plugin install app-defaults@jsdotnet-app-defaults
```

### VS Code

Add the server to `.vscode/mcp.json` in the workspace, or to the user-level MCP configuration
(**MCP: Open User Configuration**):

```json
{
  "servers": {
    "jsdotnet-app-defaults": {
      "type": "stdio",
      "command": "dnx",
      "args": ["JSdotNet.AppDefaults.Mcp", "--yes"]
    }
  }
}
```

Start it from the **MCP: List Servers** view; its output shows in the **Output** panel under
the server's name. Ask Copilot Chat "which ADRs do the app defaults have?" to verify.

### Visual Studio

Visual Studio reads a `.mcp.json` in the solution folder, so the project file above works
as is. To add it by hand, open Copilot Chat in agent mode, select the tools button, add a
server named `jsdotnet-app-defaults` of type stdio with the command
`dnx JSdotNet.AppDefaults.Mcp --yes`, and restart the chat.

### GitHub Copilot coding agent

In the repository's **Settings → Copilot → Coding agent → MCP configuration**, add:

```json
{
  "mcpServers": {
    "jsdotnet-app-defaults": {
      "type": "local",
      "command": "dnx",
      "args": ["JSdotNet.AppDefaults.Mcp", "--yes"],
      "tools": ["*"]
    }
  }
}
```

The agent's environment needs the .NET 11 SDK; install it in
`.github/workflows/copilot-setup-steps.yml` with `actions/setup-dotnet`.

### Run from source

To serve a working tree's `defaults/` while changing them, clone the repository and run the
server project; this repository's own [.mcp.json](.mcp.json) does exactly that:

```powershell
$env:JSDOTNET_DOCS_PATH = "."; dotnet run --project .\src\JSdotNet.AppDefaults.Mcp\JSdotNet.AppDefaults.Mcp.csproj
```

`JSDOTNET_DOCS_PATH` points at a `defaults/` folder or a repository root holding one. Build the
solution once first (`dotnet build JSdotNet.AppDefaults.slnx`): the first `dotnet run` in a
clean clone can exceed a host's MCP startup timeout.

To try a package before it is published:

```powershell
dotnet pack src/JSdotNet.AppDefaults.Mcp/JSdotNet.AppDefaults.Mcp.csproj -o ./local-packages
```

```powershell
dnx JSdotNet.AppDefaults.Mcp --yes --add-source ./local-packages
```

### Troubleshooting

| Symptom | Check |
|---|---|
| The server does not start | `dotnet --version` reports an 11.x SDK, and `dnx JSdotNet.AppDefaults.Mcp --yes` runs in a terminal |
| No documents load | GitHub is reachable; on a rate-limit error, set `GITHUB_TOKEN` |
| The skills cannot find the server | The server id is exactly `jsdotnet-app-defaults` |
| An old server id still answers | Remove `jsdotnet-coding-guidelines`, `jsdotnet-project-guidelines` and `jsdotnet-design-ux-guidelines` entries; their packages are retired |
| The server prints "Moved to JSdotNet.AppDefaults.Mcp" and exits | It runs a retired package; replace the entry with the one above |

### Retired packages

`JSdotNet.MCP.Guidelines` and `JSdotNet.MCP.Design` were merged into `JSdotNet.AppDefaults.Mcp`.
Their last version, 1.0.13, only prints that notice to stderr and exits; earlier versions are
unlisted.

## Start a new app

```powershell
$env:ASPIRE_INIT_SOURCE_URL = 'https://github.com/JSdotNet/app-defaults.git'
$env:ASPIRE_INIT_SOURCE_PATH = 'aspire/aspire.config.json'
aspire new
```

Pick **JSdotNet app defaults** and accept the source. Without the source, run the template
directly:

```powershell
aspire new --template-repository https://github.com/JSdotNet/app-defaults --template-path aspire/templates
```

The template scaffolds the golden setup: an AppHost with `AddDotnetProject`, ServiceDefaults,
one module (its project, `Contracts`, `Api`), the test projects, the ADR 0001 and 0002 build files,
`.editorconfig`, `AGENTS.md` with its host wrappers and a `dnx` `.mcp.json`. Then run
`aspire agent init` for the skills and record the app's own choices as ADRs.

## Change a default

A default changes through a pull request that rewrites the ADR in place (git keeps the old
text) or, where no ADR covers the topic, adds the next number. Update
[defaults/index.json](defaults/index.json) in the same change. Branch names, commit style, the
rules per folder and the review bar are in [AGENTS.md](AGENTS.md).

```powershell
dotnet build JSdotNet.AppDefaults.slnx
```

```powershell
dotnet test JSdotNet.AppDefaults.slnx
```

Merging to `main` publishes the `JSdotNet.AppDefaults.Mcp` package through
[publish-nuget.yml](.github/workflows/publish-nuget.yml) when its source changed; the server
reads documents from `main`, so a merged default reaches every project at once.
A merge by [auto-merge.yml](.github/workflows/auto-merge.yml) uses `GITHUB_TOKEN` when the
repository has no `AUTO_MERGE_TOKEN` secret, and such a push starts no workflow, so auto-merge
dispatches `publish-nuget.yml` itself with `since` set to `main`'s commit before the merge. A
manual dispatch without `since` publishes every package.
