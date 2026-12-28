# 01. Introduction and Goals

```meta
related: [".devbook/architecture/03-context-and-scope.md"]
```

This repository holds the one golden setup every new JSdotNet .NET application starts from, and
the tools that deliver it. This devbook describes the delivery: the MCP server, the C4
generator, the Aspire config source and the agent plugin. The defaults themselves are the
product's content, in `defaults/`, and are described there, not here. Beside them sits library code an
application can take as packages: `JSdotNet.Results`, `JSdotNet.Domain`,
`JSdotNet.Validation`, `JSdotNet.Handlers` and `JSdotNet.UnitOfWork`.

## Goals

```meta
```

| Goal | What it means here |
| --- | --- |
| One answer per concern | `defaults/` states one default per concern; nothing here offers variants. |
| A merged default reaches every project at once | The server reads documents from `main`, so a merge needs no package release. |
| Linked, not copied | A project's `.devbook/` links the defaults; the server, the plugin and the Aspire source carry them to it. |
| Agents cite their source | Every architectural answer an agent gives names the ADR or document behind it. |

## Stakeholders

```meta
```

| Who | Expects |
| --- | --- |
| Developer of a JSdotNet app | A scaffold and an agent that already follow the defaults. |
| Maintainer of this repository | A change to a default lands through one pull request, with CI as the gate. |
