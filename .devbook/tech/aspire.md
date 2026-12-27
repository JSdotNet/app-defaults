# Aspire

```meta
rating: adopted
```

The packages behind `JSdotNet.Aspire.Hosting`, the integration the Aspire config source ships.

## Aspire.Hosting

```meta
rating: adopted
type: framework
version: "17.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

The Aspire 17 app model the integration extends.

- **Used for** — the shared resource definitions: a health check for every project.
- **Why** — the defaults make Aspire mandatory, [ADR 0003](../../defaults/arc42/adr/0003-aspire-configuration-and-infrastructure.md).

## Aspire Database Integrations

```meta
rating: adopted
type: library
version: "17.0.0"
depends-on: [".devbook/tech/aspire.md#aspirehosting"]
```

`Aspire.Hosting.Azure.PostgreSQL` and `Aspire.Hosting.Azure.Sql`.

- **Used for** — the database resources: an Azure server when deployed, a persistent container with a
  data volume under `aspire run`.
- **Why** — the two database providers the defaults support, [ADR 0005](../../defaults/arc42/adr/0005-persistence.md).

## Aspire Azure Monitoring Integrations

```meta
rating: candidate
type: library
version: "17.0.0"
depends-on: [".devbook/tech/aspire.md#aspirehosting"]
```

`Aspire.Hosting.Azure`, `Aspire.Hosting.Azure.ApplicationInsights` and
`Aspire.Hosting.Azure.OperationalInsights`.

- **Used for** — `AddMonitoring`: a Log Analytics workspace, Application Insights on it, and the alert
  rules in `alerts.bicep`.
- **Why** — the defaults' deployed telemetry backend, [ADR 0012](../../defaults/arc42/adr/0012-observability.md).
