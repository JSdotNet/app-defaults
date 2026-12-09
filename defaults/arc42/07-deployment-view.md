---
title: "07 Deployment View"
date: 2026-12-09
status: Accepted
tags: [arc42, deployment, aspire, aspire-deploy, azure-container-apps, bicep, environments, key-vault, managed-identity]
---
# 07 Deployment View

The infrastructure a JSdotNet application runs on and which part runs where. Aspire
is the infrastructure code ([ADR 0002](adr/0002-aspire-configuration-and-infrastructure.md));
the resources it models are the [AppHost](adr/0002-aspire-configuration-and-infrastructure.md#apphost)'s. How a change gets
there is the [pipeline](building-blocks/pipeline.md); how secrets are kept is
[08 Secrets at rest](08-crosscutting-concepts.md#secrets-at-rest). A project's own
`07-deployment-view.md` links this page and adds only its environments and anything Aspire
cannot model.

```text
                              aspire publish  (AppHost ──► Bicep + container images)
                                                     │
                                                     ▼
                              aspire deploy --environment <env>
                                                     │
              ┌──────────────────────────────────────┴───────────────────────┐
              ▼                                                              ▼
  Azure Container Apps environment                         Backing resources from the AppHost
  ├── migration runner (job, runs first, then exits)       ├── the app's database
  ├── {Module}.Api container apps                          ├── Key Vault (per-environment secrets)
  ├── App (the UI)                                         ├── managed identities
  └── harness services: never deployed                     └── monitoring + alert rules
```

## Aspire is the infrastructure code

- The AppHost models every resource: projects, the UI, the database, the identity and the
  monitoring. Nothing is written by hand next to it, and nothing is changed in the portal.
- `aspire publish` generates the deployment artifacts (Bicep and container images);
  `aspire deploy` applies them. There is no second IaC tool.
- A resource Aspire cannot model yet is added through the AppHost's customization hooks.
- Alert rules are modelled in the AppHost and deploy with it.
- Development-only resources (harness services, resource MCP servers, seeding commands) are
  excluded from publish.

## Building blocks on Azure Container Apps

One Container Apps environment per application environment (for example `test` and `prod`).

| Building block | Runs as |
|---|---|
| [`{Module}.Api`](adr/0004-http-api.md#api) | A container app with its own managed identity |
| App (the UI) | A container app |
| `MigrationRunner` ([data provider](adr/0006-persistence-and-messaging.md#data-provider)) | A job that runs before the APIs start, then exits; an API never migrates on startup ([ADR 0006](adr/0006-persistence-and-messaging.md)) |
| [Test harness](adr/0010-testing.md#test-harness) | Not deployed |

- Each container app authenticates to its dependencies with its own managed identity.
- Health probes come from [ServiceDefaults](adr/0007-observability-and-resilience.md#servicedefaults)' health
  endpoints; a revision that fails them never takes traffic.

## Per-environment configuration

- Every setting and secret is an Aspire parameter, set per environment with
  `aspire secret set --environment <env>`; secrets land in that environment's Key Vault
  through `aspire deploy`.
- Each application environment has a GitHub Environment of the same name, holding its
  non-secret values and the OpenID Connect federation the pipeline signs in with.
