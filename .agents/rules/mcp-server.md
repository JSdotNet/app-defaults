---
name: mcp-server
description: Maintainer invariants for the MCP server code and its tests.
paths:
  - "src/**"
  - "tests/**"
---

# MCP server

- Serve guidance only; keep business logic out of the server.
- Include source doc ids in every response for traceability.
- `FileSystemDocumentCatalog` serves the local `defaults/` (preferring its `index.json`) when
  running locally; `GitHubDocumentCatalog` fetches from GitHub when installed as a global tool.
  A change to how documents are found or read applies to both. The one server,
  `JSdotNet.AppDefaults.Mcp`, serves all of `defaults/`; design is the `design` category.
- Every document is also a resource at `defaults://<relative path without .md>`; list and read
  results carry `ttlMs`. Keep primitives in `JSdotNet.MCP.Shared` (`Hosting/DefaultsServer`) so
  the coverage report measures them.
- Cache results; make no redundant GitHub API calls.
- New code ships with its tests. Pull requests report merged line coverage over `src/`, and no build
  fails on it (ADR 0014); `codecoverage.settings.xml` leaves out `Program` and
  `GitHubDocumentCatalog`.
