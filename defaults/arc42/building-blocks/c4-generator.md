---
title: "Building Block: C4 Generator"
date: 2026-12-28
status: Accepted
tags: [building-blocks, c4, structurizr, jsdotnet-c4, aspire-map, aspire, csproj, devbook]
---
# Building Block: C4 Generator

`JSdotNet.Generators.C4`: the `jsdotnet-c4` tool that writes the container, component and code levels of
an app's C4 model from its code ([ADR 0019](../adr/0019-generated-c4-model.md)). Part of the
[building-block view](../05-building-block-view.md); the source is
[JSdotNet.Generators.C4](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Generators.C4/README.md).

## Interfaces

| Command | Reads | Writes to `.devbook/architecture/c4/generated/` |
|---|---|---|
| `jsdotnet-c4 containers` | The AppHost's resources and the [container map](#the-container-map) | The container level |
| `jsdotnet-c4 components` | The `.csproj` graph, `<Description>` and `<C4Tags>` | `components.dsl` |
| `jsdotnet-c4 code` | The domain types | One Mermaid diagram per component |

`--check` writes nothing and fails when a generated file is stale.

## Integration

The `c4-containers`, `c4-components` and `c4-code` skills run the tool through `dnx`, so an app installs
nothing. What the app keeps for that to work:

- **`.devbook/architecture/c4/aspire-map.json`**, hand-written: one entry per AppHost resource
  naming its `<system>.<container>`, name, description and technology, and a `drop` list for
  resources the container view leaves out ([below](#the-container-map)).
- **`<Description>` on every production `.csproj`** but a module's `Contracts`, one line,
  and **`<C4Tags>`** on a module's main project with its subdomain class: `Core`,
  `Supporting` or `Generic` ([Module](../adr/0004-solution-structure.md#module)).
- **One chapter per component**: each module is a bounded context whose
  `.devbook/domain/<context>/context.md` names its component in `c4`
  (`<system>.<container>.<component>`) and its source folders in `code`. A part pulled in from
  outside the repository does the same from its `.devbook/architecture/building-blocks/<slug>.md`.
- **The domain markers of `JSdotNet.Domain`**: `IAggregateRoot`, `IEntity` and `IDomainEvent`,
  which its base types carry ([Domain Rules](domain-rules.md#base-types)). They
  are the code level's defaults, so an app on the package passes no `--markers`. The package has
  no value-object marker: a concrete `record` or `record struct` with no marker that an aggregate
  or entity holds is drawn as a value object. The tool matches by name, so an app's own markers of
  the same names, `IValueObject` included, work too; one with other names passes `--markers`.
- **`domain/` aliases**: every aggregate root, entity and value object is named in a
  `.devbook/domain/` chapter's `aliases`, or the `c4-code` report lists it.

A report line from a skill is a person's decision in one of these inputs, never an edit to a
generated file.

### The container map

`.devbook/architecture/c4/aspire-map.json` maps each resource to the C4 container it is, and is the
only hand-written input of the generated container level ([ADR 0019](../adr/0019-generated-c4-model.md)). Resources sharing an
`element` fold into one container; `drop` leaves resources out of the view.

```json
{
  "drop": ["*-browser-logs"],
  "resources": {
    "orders-api":        { "element": "orders.api", "name": "Company.Product.Orders.Api", "description": "HTTP edge of the Orders module.", "technology": "ASP.NET Core Minimal APIs" },
    "orders-migrations": { "element": "orders.migrations", "name": "MigrationRunner", "description": "Applies every module's migrations, then exits.", "technology": ".NET worker" },
    "postgres":          { "element": "orders.db", "name": "orders-db", "description": "The Orders module's schema, outbox and notifications.", "technology": "PostgreSQL" },
    "orders-db":         { "element": "orders.db" },
    "orders-files":      { "element": "orders.files", "name": "orders-files", "description": "File bytes behind IFileStorage.", "technology": "Azure Blob Storage" },
    "app":               { "element": "orders.app", "name": "App", "description": "The web UI under src/App/.", "technology": "Blazor Web App" },
    "app-maui":          { "element": "orders.app-maui", "name": "App.Maui", "description": "The desktop and phone UI under src/App/.", "technology": ".NET MAUI Blazor Hybrid" }
  }
}
```

## Dependencies

| Direction | What | Through |
|---|---|---|
| Uses it | The app's `.devbook/architecture/workspace.dsl` | `!include` of the generated files |
| Uses it | CI | `--check` on the components and code levels |
| It needs | The AppHost ([ADR 0003](../adr/0003-aspire-configuration-and-infrastructure.md#apphost)) | An isolated run, for the container level |
| It needs | [Domain Rules](domain-rules.md) | The domain markers, for the code level |
