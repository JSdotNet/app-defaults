---
title: "ADR 0013: Agent-Ready Repository"
date: 2026-11-19
status: Accepted
tags: [agents, agents-md, instructions, rules, skills, aspire-cli, mcp, dnx, claude-code, copilot, adr]
---
# ADR 0013: Agent-Ready Repository

One `AGENTS.md` holds the rules for every coding agent, each host gets a thin wrapper, and agents read
these defaults through the `jsdotnet-app-defaults` server.

## Why

- Every host reads a different instruction file, so rules copied into each drift apart.
- An agent with a shell reads live state faster through the Aspire CLI than through the dashboard MCP
  server.
- An agent that answers from memory instead of from these defaults gives answers nobody agreed on.

## Rejected

| Alternative | Why it lost |
|---|---|
| A full instruction file per host | The copies drift apart |
| The Aspire dashboard MCP server for every agent | Slower than the CLI; kept for a host without a shell |
| Skill files copied into the repository | They go stale; the host updates an installed plugin |

## Consequences

- Each new host needs its own wrapper and rule wrappers.
- Old local skill files can override the installed ones and must be removed.
- `dnx` needs the .NET 10 SDK or later on every machine that runs an agent.

## How to apply

- **One `AGENTS.md`** at the repository root holds the standing rules. Each host gets a thin
  wrapper that imports it (`CLAUDE.md`, `.github/copilot-instructions.md`); no rule is copied
  into a wrapper.
- **Path-scoped rules** for one kind of file live in `.agents/rules/<topic>.md`, wrapped per
  host (`.claude/rules/`, `.github/instructions/`).
- **Aspire skills, CLI first.** `aspire agent init --skills aspire` installs the Aspire skills.
  Agents use the CLI (`aspire describe`, `aspire logs`, `aspire otel`, resource commands);
  the dashboard MCP server is configured only for a host without a shell.
- **.NET skills.** The `dotnet/skills` skills are installed alongside.
- **The defaults server.** `.mcp.json` points at the `jsdotnet-app-defaults` server through
  `dnx`, so no global tool install is needed:

```json
{
  "mcpServers": {
    "jsdotnet-app-defaults": {
      "command": "dnx",
      "args": ["JSdotNet.AppDefaults.Mcp", "--yes"]
    }
  }
}
```

### Further reading

- [AGENTS.md](https://agents.md/)
- [Aspire agent skills](https://aspire.dev/get-started/ai-coding-agents/)
- [dotnet/skills](https://github.com/dotnet/skills)
- [defaults/ai/config/.mcp.json.md](../../ai/config/.mcp.json.md)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-11-19 | One `AGENTS.md`, wrapped per host, with path-scoped rules. | Rules were copied per host. |
