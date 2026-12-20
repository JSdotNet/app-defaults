---
title: "ADR 0009: Frontend"
date: 2026-12-07
status: Accepted
tags: [frontend, ui, blazor, maui, blazor-hybrid, razor-class-library, design-tokens, css-variables, openapi, component-catalog, aspire, adr]
---
# ADR 0009: Frontend

Every UI is built in Blazor: one component library, hosted by a Blazor Web App for the browser and by
.NET MAUI Blazor Hybrid for desktop and phone.

## Why

- Writing the UI twice, in two languages, doubles the components, the tests and the places the style
  guide can drift.
- The team builds in C#, and the API contract is already a .NET artifact, so a contract change breaks the
  UI build instead of the running app.
- Hard-coded colours and sizes drift from the project's style guide; with tokens a rebrand or dark mode
  is one change.

## Rejected

| Alternative | Why it lost |
|---|---|
| React with Vite and Tailwind | A second language and toolchain beside C# |
| Angular, Vue or Svelte | The same second language and toolchain |
| A native MAUI UI beside the web UI | Every page is written and tested twice |

## Consequences

- MAUI adds platform SDKs and workloads to the developer machine and CI, and its Aspire
  integration is in preview.
- iOS and Android runs need a dev tunnel to reach the local API.
- Platform services in the MAUI host are not covered by the Playwright suite and need their
  own tests.
- A component catalog is extra code to keep running.

## How to apply

The UI lives under `src/App/`, never in a module's Api project:

| Project | Holds | When |
|---|---|---|
| `Company.Product.App.Components` | A Razor Class Library: every page, component and layout, the design tokens stylesheet, the generated API client and the component catalog | Always |
| `Company.Product.App.Web` | A Blazor Web App that hosts the components in the browser | The app has a web UI |
| `Company.Product.App.Maui` | A .NET MAUI Blazor Hybrid app that hosts the same components in a `BlazorWebView` on Windows, macOS, iOS and Android | The app ships to desktop or phone |

The hosts stay thin: routing, authentication wiring and platform services behind interfaces
the components declare. A page or component in a host project is a defect; it moves into
`Components` so both hosts get it.

Every UI follows these rules:

- It runs as an Aspire resource in the AppHost (ADR 0002): the Web host with
  `AddDotnetProject` and `.WithBrowserLogs()`; the MAUI host with `AddMauiProject` and one
  device per target platform, reaching the API through a dev tunnel on iOS and Android.
- The MAUI host references `Company.Product.MauiServiceDefaults`, created with
  `dotnet new maui-aspire-servicedefaults`, so it gets service discovery, resilience and
  telemetry like every other resource (ADR 0004).
- It calls the API only through the client generated from the API's OpenAPI document
  (ADR 0007), registered by each host with the service-discovery address.
- It takes colours, typography, spacing and motion from the project's design tokens, kept in
  its `.devbook/design/`, as CSS custom properties in one stylesheet in `Components`, used
  from CSS isolation files. Components never hard-code a colour, font or size; a theme or
  dark mode swaps the property values, not the components.
- The component catalog is a page in `Components` that shows every shared component in
  isolation, styled by the tokens; the Web host routes it in Development only.
- The Playwright suite (ADR 0010) covers the UI end to end through the Web host. Because both
  hosts render the same components, that covers MAUI too, except its platform services.

```css
/* Components/wwwroot/tokens.css, loaded by both hosts as
   _content/Company.Product.App.Components/tokens.css */
:root {
  --jsd-color-primary: #0066cc;
  --jsd-space-md: 1rem;
}
```

```css
/* OrderCard.razor.css: isolation file reads the tokens */
.card { color: var(--jsd-color-primary); padding: var(--jsd-space-md); }
```

React, Angular, Vue and Svelte are not options, and neither are their toolchains (Vite,
Tailwind); `tech/` rates them `hold`.

### The MAUI host in the AppHost

Only an app that ships to desktop or phone has this part. Its AppHost references
`Aspire.Hosting.Maui` and `Aspire.Hosting.DevTunnels`, and adds the host with one device per target
platform, never a `ProjectReference`. iOS and Android reach the API through a dev tunnel:

```csharp
var tunnel = builder.AddDevTunnel("app-tunnel")
    .WithAnonymousAccess()
    .WithReference(api.GetEndpoint("https"));

var maui = builder.AddMauiProject("app-maui", "../../App/Company.Product.App.Maui/Company.Product.App.Maui.csproj");
maui.AddWindowsDevice().WithReference(api);
maui.AddAndroidEmulator().WithOtlpDevTunnel().WithReference(api, tunnel);
```

### Further reading

- [defaults/tech/ technology ratings](../../tech/technology-graph.md)
- [Blazor Hybrid with .NET MAUI](https://learn.microsoft.com/aspnet/core/blazor/hybrid/tutorials/maui-blazor-web-app)
- [ASP.NET Core Blazor CSS isolation](https://learn.microsoft.com/aspnet/core/blazor/components/css-isolation)
- [Aspire .NET MAUI integration](https://aspire.dev/integrations/frameworks/maui/)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-07 | Blazor and .NET MAUI Blazor Hybrid only; React is on hold. | One component set serves browser, desktop and phone. |
| 2026-11-19 | Shared rules, with a choice between Blazor and React. | Every app re-decided its stack. |
