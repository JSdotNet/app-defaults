---
title: "Tooling Technologies"
date: 2026-12-20
status: Accepted
tags: [tech, ratings, tooling, aspire, c4, jsdotnet-c4, powershell, scripts]
---
# Tooling Technologies

Orchestration and build tooling; the test tooling is in [testing.md](testing.md). Ratings and
layers: [technology-graph.md](technology-graph.md).

## Aspire

- **Rating:** adopted · **Version:** 17.0.0
- **Depends on:** [.NET](shared.md#net)
- **Used for:** the AppHost (`Microsoft.NET.Sdk` with `Aspire.Hosting.AppHost` and
  `Aspire.Hosting.Dotnet`, projects added with `AddDotnetProject`), local orchestration, the
  dashboard, `aspire publish` and `aspire deploy`, and the agent skills from `aspire agent init`.
- **Why:** [ADR 0002](../arc42/adr/0002-aspire-configuration-and-infrastructure.md),
  [ADR 0013](../arc42/adr/0013-agent-ready-repository.md).

## Aspire.AppHost.Sdk and AddProject

- **Rating:** hold
- **Used for:** nothing. Obsolete in Aspire 17; an existing AppHost migrates to
  `Microsoft.NET.Sdk` and `AddDotnetProject`.
- **Why:** [ADR 0002](../arc42/adr/0002-aspire-configuration-and-infrastructure.md).

## PowerShell

- **Rating:** adopted · **Version:** 7
- **Used for:** scripts in `scripts/` that only run commands; a script with logic is a C# file-based app.
- **Why:** [ADR 0017](../arc42/adr/0017-scripts.md).

## JSdotNet.Generators.C4

- **Rating:** adopted (`jsdotnet-c4`, run through `dnx`)
- **Depends on:** [Aspire](#aspire)
- **Used for:** generating the container, component and code levels of the devbook C4 model,
  run by the `c4-containers`, `c4-components` and `c4-code` skills.
- **Why:** [ADR 0014](../arc42/adr/0014-generated-c4-model.md).
