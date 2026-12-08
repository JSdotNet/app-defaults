# Aspire

```meta
rating: adopted
```

The packages behind `JSdotNet.AppDefaults.Hosting`, the integration the Aspire config source ships.

## Aspire.Hosting

```meta
rating: adopted
type: framework
version: "17.0.0"
depends-on: [".devbook/tech/shared.md#net-11"]
```

The Aspire 17 app model the integration extends.

- **Used for** — the shared resource definitions: a health check for every project.
- **Why** — the defaults make Aspire mandatory, [ADR 0002](../../defaults/arc42/adr/0002-aspire-configuration-and-infrastructure.md).

## Aspire Database Integrations

```meta
rating: adopted
type: library
version: "17.0.0"
depends-on: [".devbook/tech/aspire.md#aspirehosting"]
```

`Aspire.Hosting.PostgreSQL` and `Aspire.Hosting.SqlServer`.

- **Used for** — the database resources with a persistent data volume.
- **Why** — the two providers the defaults' template offers, [ADR 0006](../../defaults/arc42/adr/0006-persistence-and-messaging.md).
