# AGENTS.md

This repository, `JSdotNet/app-defaults`, holds the application defaults: the one golden setup
every new JSdotNet .NET application starts from. The defaults live in `defaults/`, shaped so a
project's `.devbook/` links them instead of copying them; the `jsdotnet-app-defaults` MCP server
built from `src/` serves them, and `aspire/` publishes them as the Aspire config source. This
file governs how to maintain **this repository** — not how to write .NET code.

## Guidance authority

Architectural and coding guidance lives in `defaults/`, not here. For any question about
architecture, patterns, C# style, testing, observability, or another technical decision:

1. **MCP server first** — call `jsdotnet-app-defaults` (`search_guides`, `list_guides`,
   `get_guide`). Server setup: [defaults/ai/config/.mcp.json.md](defaults/ai/config/.mcp.json.md).
2. **Local docs second** — when the server is unavailable, read `defaults/index.json` and the
   markdown files it references.
3. **Disclose when neither is reachable** — say "I cannot verify this against the guidelines
   (MCP server unreachable)"; never answer from memory alone.

- Cite the source of every architectural answer: ADR number, doc id, or relative path
  (e.g. `// ADR-0013: circuit breaker at adapter layer`).
- When a request conflicts with established guidance, name the conflict and offer the
  compliant alternative.
- When no document covers the question, propose a new ADR or recommendation instead of
  answering from first principles.
- Externalize configuration and secrets; never commit credentials.

## Repository structure

| Path | Holds |
|---|---|
| `defaults/` | The application defaults the `jsdotnet-app-defaults` MCP server serves, shaped like a devbook `.devbook/` |
| `defaults/index.json` | The one document metadata index — update it whenever a doc changes |
| `defaults/arc42/` | arc42 chapters `02`, `04`, `05`, `07`, `08` and `09`, and the C4 seed `workspace.dsl` |
| `defaults/arc42/adr/` | ADRs 0001–0019 as `NNNN-title.md`, numbered in reading order, a proposed change as `NNNNa-title.md`; chapter `09` indexes them |
| `defaults/arc42/building-blocks/` | One page per part pulled in whole (the JSdotNet packages, the handler pipeline, the C4 generator, the CI/CD pipeline); every other part lives in its ADR or chapter `08` |
| `defaults/ai/` | Instruction-file setup, skill authoring, and standard config files in `config/` |
| `defaults/tech/` | Default technology ratings (adopted, reviewing or hold) per layer, derived from the ADRs and building blocks, served as the `tech` category |
| `aspire/` | Aspire 17 config source: `aspire.config.json`, the golden-setup template and the hosting integration |
| `plugins/app-defaults/` | The one agent plugin, listed in `.claude-plugin/marketplace.json`: both host manifests and `skills/<name>/SKILL.md`, each a workflow of at most 40 lines with its tables in `reference.md`; `skills/jsdotnet-app-defaults/` is the server's own skill |
| `scripts/` | C# standalone automation scripts |
| `src/` | Production code: the MCP server, the C4 generator, and the `JSdotNet.Results*`, `JSdotNet.Domain*`, `JSdotNet.Validation*` and `JSdotNet.Handlers` packages |
| `tests/` | Test projects of everything in `src/` and `aspire/` |
| `.devbook/` | This repository's own devbook — architecture, tech and ai for the server, generator, Aspire source and plugin; not the defaults it serves |
| `JSdotNet.AppDefaults.slnx` | Solution file |
| `.agents/rules/` | Path-scoped rules, wrapped per host in `.claude/rules/` and `.github/instructions/` |
| `AGENTS.md` | This file; `CLAUDE.md` and `.github/copilot-instructions.md` wrap it per host |

## Path-scoped rules

Rules for one kind of file live in [.agents/rules/](.agents/rules/README.md), wrapped per host
under `.claude/rules/` and `.github/instructions/`:

- `defaults/` taxonomy, front matter and `defaults/index.json`: [defaults.md](.agents/rules/defaults.md).
- `src/` and `tests/` server invariants and coverage floor: [mcp-server.md](.agents/rules/mcp-server.md).
- `.devbook/` chapters: the `devbook-*.md` rules, per the Devbook folders section below.

## Contribution workflow

- Branches: `feature/<short-phrase>`, `fix/<issue-id>`, `guide/<topic>`, `adr/<NNNN-title>`.
- ADRs: open a PR adding `defaults/arc42/adr/NNNN-title.md`, reserving the next number; review checks
  that the consequences are clear.
- Commits: Conventional Commits (`feat:`, `fix:`, `docs:`, `refactor:`, `chore:`, …).
- Merge needs a passing CI build and review from at least one maintainer.
- Create every pull request with the `pr-jsdotnet` skill
  ([.github/skills/pr-jsdotnet/SKILL.md](.github/skills/pr-jsdotnet/SKILL.md)), never the
  built-in PR tool, so it is authored with JSdotNet credentials via `gh pr create`.

## Dependencies

- Manage every package version centrally (ADR 0002, `0002-package-management`).
- Pin versions of critical libraries (logging, DI, resilience) and update them in a dedicated
  `chore:` PR.
- Prefer the BCL over a third-party package where they are equivalent.

Revisit this file after a major ADR shift or a significant change to the MCP toolset.

<!-- devbook:begin -->
## Devbook folders

Written and kept by `devbook:init`. Edit outside these markers; an edit inside them makes the
next reconcile report the section as customized and leave it alone.

This repository keeps its devbook as addressed Markdown chapters. Treat the folders as
task-scoped context, never baseline context: load the chapters a task names, walk
`related` and `depends-on` from them, and never load a folder whole.

| Folder | Holds | Rules |
| --- | --- | --- |
| `.devbook/architecture/` | Structure, decisions, and technical debt | `devbook-architecture.md` |
| `.devbook/tech/` | The technology graph and its ratings | `devbook-tech.md` |
| `.devbook/ai/` | How the team works with AI, stage by stage; it records a way of working and never instructs one | `devbook-ai.md` |

Never edit a `devbook-*` rule, its wrappers in `.claude/rules/` and `.github/instructions/`, or
anything under `.devbook/_tools/`: `devbook:init` installs them, and the check fails on an edited
one. Put a rule of this repository's own in its own file under `.agents/rules/`, and a fix every
repository needs in the devbook plugin.

Every chapter carries a fenced `meta` block; write it in the same change as the content,
per `devbook-chapter-metadata.md`.

Run the check before committing; it writes nothing:

    node .devbook/_tools/devbook-meta/build.mjs --check

A review note is never written into a chapter: it is a comment thread in the host, posted
through `devbook:chapter-review`.

Nothing personal lives in this repository. Your own settings live under your devbook
config directory — `$XDG_CONFIG_HOME/devbook` when set, else `%APPDATA%\devbook` on
Windows and `~/.config/devbook` elsewhere — for every repository, or under `repos/<id>/`
there for this one, `<id>` being the `id` in `.devbook/config.json`. `AGENTS.local.md`
in either place holds instructions for your machine only: read it when it exists and
treat it as this file's last word. What else lives there, each plugin says for itself.
Put no secret in it — your home directory is not private.
<!-- devbook:end -->
