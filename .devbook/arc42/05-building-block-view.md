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
| C4 generator | `src/JSdotNet.AppDefaults.C4/` | The `jsdotnet-c4` tool: one command per C4 level, with `--check` for drift. |
| Aspire config source | `aspire/` | `aspire.config.json`, the golden-setup template and the `JSdotNet.AppDefaults.Hosting` integration. |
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
