---
name: test-server
description: "Smoke-test the jsdotnet-app-defaults MCP server after install, upgrade or a content change: each tool, a search and the usage log, with a pass or fail per check. Use when: the server was just installed or upgraded, tools return nothing, or a document seems missing."
---

# Test the jsdotnet-app-defaults server

Run each check in order and report pass or fail with what came back. Failures:
[reference.md](reference.md).

| # | Call | Pass when |
|---|---|---|
| 1 | `list_guides()` | Entries in every category: `adrs`, `designs`, `structures`, `ai`, `config`, `tech` |
| 2 | `list_guides_by_type("config")` | ≥1 entry, all of category `config` |
| 3 | `search_guides("package management")` | `0002-package-management` is in the results |
| 4 | `search_guides_by_tag("cqrs")` | ≥1 result, every one carrying the tag |
| 5 | `get_guide("0004-solution-structure")` | Full markdown with headings |
| 6 | `get_usage_logs(20)` | The calls made above are among them, each with `toolName`, `timestamp`, `succeeded` and `repository`, which is null outside a git checkout |

Close with one line: all passed, or the failing check numbers and the likely cause.
