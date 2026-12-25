---
title: "ADR 0016a: MCP Server in a Local-First App"
date: 2026-12-25
status: Proposed
tags: [mcp, model-context-protocol, local-first, desktop, loopback, streamable-http, origin, dns-rebinding, grants, scopes, audit, security, adr]
---
# ADR 0016a: MCP Server in a Local-First App

**A proposed addition to [ADR 0016](0016-setting-up-mcp.md): a local-first desktop app hosts its MCP server in its
own process, on loopback, and gives each agent a grant with scopes.** An app opts in by naming this record in its
own decision record. An app with an Api host keeps ADR 0016 there.

## Why

- ADR 0016 puts the server in the Api host and has the identity provider issue its tokens. A local-first app
  has neither.
- The data and the running modules are in the app's process. A server beside it would open the same database as a
  second writer, and the app's screens would miss its changes.
- Loopback is not a boundary by itself. Any program on the machine can reach the port, and so can a web page
  through DNS rebinding.
- A user runs several agents. Each needs its own limits, and stopping one must not stop the others.

## Rejected

| Alternative | Why it lost |
|---|---|
| A stdio server | A process per agent session: a second writer to the database, or a proxy to the app |
| No authentication, because only this machine can call | Every local program could then use every tool |
| One token for every agent, in the client's configuration file | It does not show who acts, cannot be withdrawn for one agent, and leaks with the file |
| An OAuth server inside the app | It rebuilds an identity provider for one user the operating system already knows |

## Consequences

- The tools work only while the app runs. An agent started earlier may have to reconnect.
- The app needs a screen where the user sees, changes and withdraws grants.
- The app writes its own way of handing out tokens, which needs a security review.
- Another program running as the same user can still pose as an agent. The grant limits what it reaches and the
  audit shows it.

## How to apply

When accepted, it replaces these parts of [ADR 0016](0016-setting-up-mcp.md) for a local-first app: the Api
host, the authorization server and token exchange. The rest stays: the C# SDK, stateless Streamable HTTP, a tool
in the file of its use case, the handler pipeline, tool annotations, the server's own skill, rate limits and
audit.

### Host

- The desktop head hosts the endpoint, and it alone references `Microsoft.AspNetCore.App`. A phone hosts no
  server.
- A tool calls the handlers and stores the app already runs. The server composes none of its own.
- It binds to `127.0.0.1` and `::1` only, on one fixed port the user can change. When the port is taken, the app
  reports it and tries no other, because every client's registration names the port.
- A development web host maps the same endpoint, so the tools run and are tested through Aspire.

### Every request

```mermaid
flowchart LR
    Call["Request"] --> Origin{"Origin absent or loopback?"}
    Origin -->|"no"| Forbidden["403"]
    Origin -->|"yes"| Token{"Valid token?"}
    Token -->|"no"| Unauthorized["401"]
    Token -->|"yes"| Scope{"Grant has the tool's scope?"}
    Scope -->|"no"| Refused["Refused, audited"]
    Scope -->|"yes"| Handler["Handler, audited"]
```

- The `Origin` check comes first and is never switched off. The MCP specification requires it against DNS
  rebinding.
- Each tool names one scope, checked by a named policy ([ADR 0011](0011-security.md)). A tool that names none is
  refused to everyone, and `tools/list` leaves out what the caller cannot use.

### Grants

- A **grant** belongs to one agent registration and holds its scopes. An agent asks for one, and the user allows
  it in the app's own window. No tool changes the grant of its own caller.
- The client's configuration file holds no usable secret. The agent gets a short-lived token over a channel that
  the operating system limits to the signed-in user, such as a named pipe. The app decides which channel.
- Withdrawing a grant or changing its scopes takes effect on the next call, not when a token expires.
- What the app keeps about a grant is protected by the operating system's own data protection.

### Hard to undo

- A destructive tool is confirmed by the user in the app's window, not by the agent.
- An update tool takes the version the agent read. A stale one is refused as `Conflict`
  ([ADR 0005](0005-persistence.md)).
- The audit record of ADR 0016 is kept on the device for a fixed time, and the user can read it in the app.
  Repeated failed tokens are slowed down or locked out.

### Further reading

- [MCP specification: Streamable HTTP](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http)
