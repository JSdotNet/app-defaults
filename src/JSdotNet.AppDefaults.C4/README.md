# JSdotNet.AppDefaults.C4

Generates the lower levels of a devbook C4 model from a .NET repository, as the Structurizr
fragments under `.devbook/arc42/c4/generated/` that `workspace.dsl` includes. No person edits
what it writes. The `c4-containers`, `c4-components` and `c4-code` skills of the
`jsdotnet-app-defaults` MCP server run it; their `reference.md` holds each level's rules.

```bash
dnx JSdotNet.AppDefaults.C4 --yes -- <level> [options]
```

| Level | Reads | Writes |
|---|---|---|
| `containers` | An isolated AppHost instance (`--apphost`), or saved `aspire describe --format mermaid` output (`--describe`), mapped through `.devbook/arc42/c4/aspire-map.json` | `containers.dsl` |
| `components` | Every `.csproj` (no build): `<Description>`, `<C4Tags>`, `ProjectReference`; and the `c4` and `code` of each `domain/` `context.md` and building block | `components.dsl` |
| `code` | A restored solution loaded with Roslyn (`--solution`), the types marked by the domain abstractions (`--markers`) and the unmarked records they hold, the `code` of each `context.md` and building block, and the `domain/` aliases | `code.dsl` and `code/<component>.mmd` |

Every level takes `--root <repository>` (default: the current folder) and `--check`, which
writes nothing and exits `1` when a committed file differs. Each report line goes to standard
error and never changes the exit code. Exit codes: `0` written or current, `1` drift under
`--check`, `2` a bad argument, `3` a source that did not load whole, so nothing was written.
