---
title: "Tooling Technologies"
date: 2026-12-20
status: Accepted
tags: [tech, ratings, tooling, aspire, c4, jsdotnet-c4, powershell, scripts, azure-container-apps, azure-monitor, application-insights, github-actions, dependabot, codeql]
---
# Tooling Technologies

Orchestration, hosting, monitoring, CI/CD and build tooling; the test tooling is in [testing.md](testing.md). Ratings and
layers: [technology-graph.md](technology-graph.md).

## Aspire

- **Rating:** adopted · **Version:** 17.0.0
- **Depends on:** [.NET](shared.md#net)
- **Used for:** the AppHost (`Microsoft.NET.Sdk` with `Aspire.Hosting.AppHost` and
  `Aspire.Hosting.Dotnet`, projects added with `AddDotnetProject`), local orchestration, the
  dashboard, `aspire publish` and `aspire deploy`, and the agent skills from `aspire agent init`.
- **Why:** [ADR 0004](../arc42/adr/0004-aspire-configuration-and-infrastructure.md),
  [ADR 0018](../arc42/adr/0018-agent-ready-repository.md).

## Aspire.AppHost.Sdk and AddProject

- **Rating:** hold
- **Used for:** nothing. Obsolete in Aspire 17; an existing AppHost migrates to
  `Microsoft.NET.Sdk` and `AddDotnetProject`.
- **Why:** [ADR 0004](../arc42/adr/0004-aspire-configuration-and-infrastructure.md).

## PowerShell

- **Rating:** adopted · **Version:** 7
- **Used for:** scripts in `scripts/` that only run commands; a script with logic is a C# file-based app.
- **Why:** [ADR 0015](../arc42/adr/0015-scripts.md).

## Azure Container Apps

- **Rating:** adopted (`Aspire.Hosting.Azure.AppContainers`)
- **Depends on:** [Aspire](#aspire)
- **Used for:** hosting every deployed service, the UI and the migration runner, deployed with
  `aspire deploy`.
- **Why:** [ADR 0004](../arc42/adr/0004-aspire-configuration-and-infrastructure.md),
  [07 Deployment View](../arc42/07-deployment-view.md).

## Azure Monitor

- **Rating:** adopted · **Version:** 17.0.0 (`Aspire.Hosting.Azure.ApplicationInsights`), 1.6.0
  (`Azure.Monitor.OpenTelemetry.AspNetCore`)
- **Depends on:** [Aspire](#aspire), [OpenTelemetry](shared.md#opentelemetry)
- **Used for:** the telemetry backend and alert rules of deployed environments; the Aspire dashboard
  stays the local one.
- **Why:** [ADR 0012](../arc42/adr/0012-observability.md).

## GitHub Actions

- **Rating:** adopted
- **Used for:** the pull request checks, the deployment and the checks after it.
- **Why:** [the pipeline](../arc42/building-blocks/ci-cd-pipeline.md).

## Dependabot

- **Rating:** adopted
- **Depends on:** [GitHub Actions](#github-actions)
- **Used for:** weekly dependency updates, as grouped pull requests.
- **Why:** [the pipeline](../arc42/building-blocks/ci-cd-pipeline.md).

## CodeQL

- **Rating:** adopted
- **Depends on:** [GitHub Actions](#github-actions)
- **Used for:** security analysis of the code, a required check on every pull request.
- **Why:** [the pipeline](../arc42/building-blocks/ci-cd-pipeline.md).

## JSdotNet.Generators.C4

- **Rating:** adopted (`jsdotnet-c4`, run through `dnx`)
- **Depends on:** [Aspire](#aspire), [Structurizr DSL](shared.md#structurizr-dsl)
- **Used for:** generating the container, component and code levels of the devbook C4 model,
  run by the `c4-containers`, `c4-components` and `c4-code` skills.
- **Why:** [ADR 0019](../arc42/adr/0019-generated-c4-model.md).
