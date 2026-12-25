# C4 containers reference

## Architecture folder

`.devbook/architecture/` when the repository has it, `.devbook/arc42/` otherwise. The tool picks it on
every run and never reads or writes both; `c4/aspire-map.json` and `c4/generated/` below are inside it.

## `aspire-map.json`

`c4/aspire-map.json` sits beside `generated/`, never in it, because a person
edits it.

```json
{
  "drop": ["storybook", "*-browser-logs"],
  "resources": {
    "api":    { "element": "shop.api", "name": "API", "description": "Takes orders.", "technology": "ASP.NET Core" },
    "shopdb": { "element": "shop.db", "name": "Database", "description": "Holds orders.", "technology": "PostgreSQL" },
    "orders": { "element": "shop.db" }
  }
}
```

| Key | Meaning |
|---|---|
| `drop` | Resource names a container view leaves out; `*` matches any run of characters. A name starting `__` is Aspire's own and always left out |
| `resources.<name>.element` | The container, `<system>.<container>`, declared under `!element <system>` |
| `name`, `description`, `technology` | The container's fields; the first resource that gives one wins |

Resources sharing an `element` fold into one container, the way a database's own databases
fold into the server.

## What it writes

`c4/generated/containers.dsl`: one `!element <system> { … }` per system holding its containers in
identifier order, then one `"References"` relationship per reference between two different
containers. `workspace.dsl` includes it after the systems it reopens. Output is LF and
byte-stable for the same AppHost.

## Options

| Option | Meaning |
|---|---|
| `--apphost <project>` | Start an isolated instance: `aspire start --isolated`, `aspire describe --format mermaid`, then `aspire stop --pid` of that instance, even on failure |
| `--describe <file>` | Read saved describe output instead (`-` reads stdin); exactly one of the two |
| `--map`, `--output`, `--root` | Override the mapping file, the output file, the repository root |
| `--aspire <cli>` | The Aspire CLI to run; default `aspire` |
| `--check` | Write nothing; exit `1` when the committed file differs |

## Report lines

Prefixed `containers:` on stderr; none changes the exit code.

| Line | Person's fix |
|---|---|
| `resource `x` has no mapping` | Map it in `resources` or add it to `drop` |
| `container `s.c` has no description` | Give one of its resources a `description` |
| `maps to `…`, not a container identifier` | Make `element` two parts |
| `gives `s.c` the <field> …, but an earlier resource gave …` | Keep the field on one resource |
| `mapping names `x`, which the describe output does not hold` | Remove the stale entry |
| `line N: … was skipped` | The describe output changed shape; report it upstream |

`aspire stop … failed` means the isolated instance is still running: stop it by hand with
`aspire stop --pid <pid>`.
