# 05. Building Block View

```meta
c4: [system]
```

![Containers](c4:containers)

| Block | Code | Responsibility |
| --- | --- | --- |
| Defaults | `defaults/` | The content: ADRs, arc42 chapters, ratings, AI setup and config files, registered in `index.json`. Rules: `.agents/rules/defaults.md`. |
| MCP server | `src/JSdotNet.AppDefaults.Mcp/` | The `jsdotnet-app-defaults` stdio host, packed as a .NET tool and run with `dnx`. |
| Server library | `src/JSdotNet.MCP.Shared/` | The document catalogs (file system and GitHub), the tools, prompts, resources, served skills and usage log. |
| C4 generator | `src/JSdotNet.Generators.C4/` | The `jsdotnet-c4` tool: one command per C4 level, with `--check` for drift. |
| Domain packages | `src/JSdotNet.Results*/`, `src/JSdotNet.Domain*/`, `src/JSdotNet.Validation*/`, `src/JSdotNet.Handlers/`, `src/JSdotNet.UnitOfWork/` | Seven libraries an application references: results, entities and named rules, rule proofs, rules on forms, the handler pipeline, and the unit of work. The three analyzer and generator projects ship inside `JSdotNet.Results` and `JSdotNet.Domain`. |
| Aspire config source | `aspire/` | `aspire.config.json`, the golden-setup template and the `JSdotNet.Aspire.Hosting` integration. |
| Agent plugin | `plugins/app-defaults/` | The skills, listed in `.claude-plugin/marketplace.json` for both hosts. |

## Shared Rules

```meta
```

- The server never embeds the documents: it reads `defaults/` from a local path when
  `JSDOTNET_DOCS_PATH` is set, and from GitHub `main` otherwise, with `index.json` as the
  catalog and directory traversal as the fallback.
- Every block builds from `JSdotNet.AppDefaults.slnx` under one `Directory.Packages.props`,
  and the tests for it live under `tests/`. Server invariants and the coverage floor are
  `.agents/rules/mcp-server.md`.
- The domain packages reference no other block and no `Backlog.*` project, and
  `JSdotNet.Domain.ArchitectureTests` checks their project files. This repository holds the only
  source of these packages; `JSdotNet/Backlog` consumes them from nuget.org.
- `defaults/` prescribes the domain packages, in the `building-blocks/` pages `results.md`,
  `domain-rules.md`, `validation.md`, `handler-pipeline.md` and `unit-of-work-and-outbox.md`,
  chapter `08`, ADR 0005, ADR 0007, ADR 0014, ADR 0006 and ADR 0008, so a
  change to their public API changes those documents with it. The golden-setup
  template references `JSdotNet.Results`, `JSdotNet.Domain`, `JSdotNet.Validation`,
  `JSdotNet.Handlers` and, in its unit tests, `JSdotNet.Domain.Testing`. Its
  `Directory.Packages.props` pins the version, published on nuget.org. The handler pipeline comes
  from `JSdotNet.Handlers`; the template holds no copy of it.
