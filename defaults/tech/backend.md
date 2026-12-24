---
title: "Backend Technologies"
date: 2026-12-24
status: Accepted
tags: [tech, ratings, backend, aspnet-core, minimal-apis, ef-core, resilience, authentication, mcp, scalar, service-discovery, azure-identity, kiota, agent-framework, microsoft-extensions-ai, microsoft-extensions-validation, jsdotnet-results, jsdotnet-domain, jsdotnet-validation, jsdotnet-handlers, signalr, blob-storage]
---
# Backend Technologies

The Api host, application layer, persistence, security, MCP and agents. Ratings and layers:
[technology-graph.md](technology-graph.md).

## ASP.NET Core Minimal APIs

- **Rating:** adopted · **Version:** 11.0.0 (`Microsoft.AspNetCore.OpenApi`)
- **Depends on:** [.NET](shared.md#net), [OpenAPI](shared.md#openapi)
- **Used for:** an endpoint in each use case's file, native OpenAPI
  with Scalar in development, and Problem Details for every error.
- **Why:** [ADR 0009](../arc42/adr/0009-http-api.md).

## Scalar

- **Rating:** adopted (`Scalar.AspNetCore`)
- **Depends on:** [ASP.NET Core Minimal APIs](#aspnet-core-minimal-apis), [OpenAPI](shared.md#openapi)
- **Used for:** browsing and calling the Api from its OpenAPI document, in development only.
- **Why:** [ADR 0009](../arc42/adr/0009-http-api.md).

## Kiota

- **Rating:** reviewing (`Microsoft.OpenApi.Kiota`, `Microsoft.Kiota.Bundle`)
- **Depends on:** [.NET](shared.md#net), [OpenAPI](shared.md#openapi)
- **Used for:** generating a C# client for a consumer outside the app from the Api's OpenAPI document. A
  client inside the app shares `.Contracts` instead. Not a default yet: an app that picks it records
  that in its own ADR.
- **Why:** [ADR 0009](../arc42/adr/0009-http-api.md#clients) leaves the generator for outside clients open.

## Entity Framework Core

- **Rating:** adopted · **Version:** 11.0.0
- **Depends on:** [.NET](shared.md#net)
- **Used for:** all data access, only under a module's `Storage/` folder, or the
  [data project](../arc42/adr/0005-persistence.md#when-storage-is-a-project-of-its-own)
  that replaces it. The provider package is the app's choice.
- **Why:** [ADR 0005](../arc42/adr/0005-persistence.md).

## Microsoft.Extensions.Validation

- **Rating:** adopted · **Version:** 11.0.0 (in the ASP.NET Core shared framework)
- **Depends on:** [.NET](shared.md#net)
- **Used for:** validating commands and queries in the handler pipeline, and Blazor forms:
  `[ValidatableType]` models and one `AddValidation()` call per assembly.
- **Why:** [ADR 0007](../arc42/adr/0007-application-layer.md),
  [08 Validation](../arc42/08-crosscutting-concepts.md#validation).

## JSdotNet.Results

- **Rating:** adopted · **Version:** 1.0.29 ([nuget.org](https://www.nuget.org/packages/JSdotNet.Results/1.0.29),
  [source](../../src/JSdotNet.Results/README.md))
- **Depends on:** [.NET](shared.md#net), [C#](shared.md#c)
- **Used for:** the `Result` union every handler and domain behaviour returns, with the analyzers
  `JSRES001` and `JSRES002`, and `ToResultAsync`, which reads an Api's answer back into one for a typed
  client.
- **Why:** [ADR 0007](../arc42/adr/0007-application-layer.md),
  [Building Block: Results](../arc42/building-blocks/results.md).

## JSdotNet.Domain

- **Rating:** adopted · **Version:** 1.0.29 ([nuget.org](https://www.nuget.org/packages/JSdotNet.Domain/1.0.29),
  [source](../../src/JSdotNet.Domain/README.md))
- **Depends on:** [JSdotNet.Results](#jsdotnetresults)
- **Used for:** the aggregate and entity bases, the domain markers, and named `Guard` and `Effect`
  rules, with the `JSDOM` analyzers and the generator of the rule catalog.
  `JSdotNet.Domain.Testing` proves each rule in the test run.
- **Why:** [ADR 0006](../arc42/adr/0006-domain-layer.md),
  [ADR 0014](../arc42/adr/0014-testing.md),
  [08 Domain model](../arc42/08-crosscutting-concepts.md#domain-model).

## JSdotNet.Validation

- **Rating:** adopted · **Version:** 1.0.29 ([nuget.org](https://www.nuget.org/packages/JSdotNet.Validation/1.0.29),
  [source](../../src/JSdotNet.Validation/README.md))
- **Depends on:** [JSdotNet.Domain](#jsdotnetdomain),
  [Microsoft.Extensions.Validation](#microsoftextensionsvalidation)
- **Used for:** `CommandValidator` in the handler pipeline, and `[Rule<T>]`, which puts a domain rule on
  a command or a form. `JSdotNet.Validation.Blazor` shows an error on its field.
- **Why:** [ADR 0007](../arc42/adr/0007-application-layer.md),
  [Building Block: Handler Pipeline](../arc42/building-blocks/handler-pipeline.md).

## JSdotNet.Handlers

- **Rating:** adopted · **Version:** 1.0.29 ([nuget.org](https://www.nuget.org/packages/JSdotNet.Handlers/1.0.29),
  [source](../../src/JSdotNet.Handlers/README.md))
- **Depends on:** [JSdotNet.Validation](#jsdotnetvalidation)
- **Used for:** the command and query handler interfaces and `AddHandlers` with its tracing, validation
  and errors decorators. `Company.Product.Core` references it for every module.
- **Why:** [ADR 0007](../arc42/adr/0007-application-layer.md),
  [Building Block: Handler Pipeline](../arc42/building-blocks/handler-pipeline.md).

## JSdotNet.UnitOfWork

- **Rating:** reviewing · **Version:** 1.0.35 ([nuget.org](https://www.nuget.org/packages/JSdotNet.UnitOfWork/1.0.35),
  [source](../../src/JSdotNet.UnitOfWork/README.md))
- **Depends on:** [JSdotNet.Domain](#jsdotnetdomain), [Entity Framework Core](#entity-framework-core)
- **Used for:** the unit of work and domain event handler contracts, the outbox dispatcher of a
  `[Durable]` event handler, the transaction modules in one database share, and the read-only `DbContext`
  a query reads through. Split out of `JSdotNet.Handlers`, which carried the first four until 1.0.29.
- **Why:** [ADR 0005](../arc42/adr/0005-persistence.md), [ADR 0005a](../arc42/adr/0005a-shared-transaction-across-modules.md),
  [Building Block: Unit of Work and Outbox](../arc42/building-blocks/unit-of-work-and-outbox.md).

## Microsoft.Extensions.Http.Resilience

- **Rating:** adopted · **Version:** 11.0.0
- **Depends on:** [.NET](shared.md#net)
- **Used for:** the standard resilience handler on every HTTP client, from ServiceDefaults.
  Polly v8 pipelines only for non-HTTP adapters.
- **Why:** [ADR 0013](../arc42/adr/0013-resilience.md).

## ASP.NET Core SignalR

- **Rating:** adopted · **Version:** 11.0.0 (in the ASP.NET Core shared framework; the client from
  `Microsoft.AspNetCore.SignalR.Client`)
- **Depends on:** [ASP.NET Core Minimal APIs](#aspnet-core-minimal-apis)
- **Used for:** the change hub of an Api host, which forwards change notices to the screens after a
  commit; Azure SignalR Service when the Api scales out.
- **Why:** [ADR 0008](../arc42/adr/0008-messaging.md#to-the-frontend).

## Microsoft.Extensions.ServiceDiscovery

- **Rating:** adopted · **Version:** 11.0.0
- **Depends on:** [.NET](shared.md#net)
- **Used for:** resolving a service by its AppHost resource name on every HTTP client, from
  ServiceDefaults.
- **Why:** [ADR 0012](../arc42/adr/0012-observability.md).

## Azure.Identity

- **Rating:** adopted
- **Depends on:** [.NET](shared.md#net)
- **Used for:** the managed identity credential for every Azure resource that supports one, instead of
  a key or connection secret.
- **Why:** [ADR 0003](../arc42/adr/0003-aspire-configuration-and-infrastructure.md).

## Azure Blob Storage

- **Rating:** adopted
- **Depends on:** [Azure.Identity](#azureidentity)
- **Used for:** the bytes behind an app's `IFileStorage` port, from an adapter in the module's `Storage/`
  folder; Azurite runs it locally.
- **Why:** [08 File storage](../arc42/08-crosscutting-concepts.md#file-storage).

## JWT bearer and OpenID Connect handlers

- **Rating:** adopted · **Version:** 11.0.0
- **Depends on:** [ASP.NET Core Minimal APIs](#aspnet-core-minimal-apis),
  [OpenID Connect and OAuth 2.1](shared.md#openid-connect-and-oauth-21)
- **Used for:** full token validation. `Microsoft.Identity.Web` for Entra ID;
  `Microsoft.AspNetCore.Authentication.JwtBearer` and `.OpenIdConnect` for other providers.
  Keycloak runs locally through `Aspire.Hosting.Keycloak` (preview).
- **Why:** [ADR 0011](../arc42/adr/0011-security.md).

## MCP C# SDK

- **Rating:** adopted · **Version:** 2.x (`ModelContextProtocol`)
- **Depends on:** [ASP.NET Core Minimal APIs](#aspnet-core-minimal-apis)
- **Used for:** an app's MCP server, stateless Streamable HTTP inside its Api host.
- **Why:** [ADR 0016](../arc42/adr/0016-setting-up-mcp.md).

## Microsoft.Extensions.AI

- **Rating:** adopted
- **Depends on:** [.NET](shared.md#net)
- **Used for:** `IChatClient`, the only model abstraction application code sees.
- **Why:** [ADR 0017](../arc42/adr/0017-agents-in-applications.md).

## Microsoft Agent Framework

- **Rating:** adopted · **Version:** 1.x
- **Depends on:** [Microsoft.Extensions.AI](#microsoftextensionsai)
- **Used for:** agents and agent workflows inside an app, models from Microsoft Foundry behind
  one adapter, through `Aspire.Azure.AI.Projects` and `Aspire.Azure.AI.Extensions.OpenAI`.
- **Why:** [ADR 0017](../arc42/adr/0017-agents-in-applications.md).

## Aspire.Azure.AI.OpenAI and Aspire.Azure.AI.Inference

- **Rating:** hold
- **Used for:** nothing. Discontinued; `Aspire.Azure.AI.Projects` and
  `Aspire.Azure.AI.Extensions.OpenAI` replace them.
- **Why:** [ADR 0017](../arc42/adr/0017-agents-in-applications.md).
