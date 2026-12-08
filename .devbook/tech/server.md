# Server

```meta
rating: adopted
```

The packages behind `JSdotNet.AppDefaults.Mcp` and `JSdotNet.MCP.Shared`.

## MCP C# SDK

```meta
rating: adopted
type: library
version: "2.2.0"
depends-on: [".devbook/tech/shared.md#net-11", ".devbook/tech/shared.md#model-context-protocol"]
```

The `ModelContextProtocol` package: the server host, its stdio transport and the attribute-based tools and prompts.

- **Used for** — every MCP primitive the server exposes.
- **Why** — the official SDK the defaults prescribe for MCP in .NET.

## Microsoft.Extensions.Hosting

```meta
rating: adopted
type: library
version: "11.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

The generic host the server starts from, with its logging sent to standard error.

- **Used for** — dependency injection, configuration and lifetime of the server process.
- **Why** — the BCL-adjacent host the SDK builds on.

## Microsoft.Extensions.Caching.Memory

```meta
rating: adopted
type: library
version: "11.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

The in-memory cache in front of the GitHub document catalog.

- **Used for** — caching `index.json` and documents read from `main` with a sliding expiration.
- **Why** — enough for one process per session; no distributed cache is needed.
