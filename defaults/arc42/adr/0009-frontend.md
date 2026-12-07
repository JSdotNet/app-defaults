---
title: "ADR 0009: Frontend"
date: 2026-12-06
status: Accepted
tags: [frontend, ui, blazor, maui, blazor-hybrid, razor-class-library, design-tokens, css-variables, openapi, component-catalog, aspire, adr]
---
# ADR 0009: Frontend

## Context

An app may need a web UI, a desktop and phone app, or both. Writing the UI twice, in two
languages, doubles the components, the tests and the places the style guide can drift. The
team builds in C#, and the API contract is already a .NET artifact. Hard-coded colours and
sizes drift from the style guide in `defaults/design/`.

## Decision

**Blazor for web, .NET MAUI Blazor Hybrid for desktop and phone, one component library for
both.** The UI lives under `src/App/`, never in a module's Api project:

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
  telemetry like every other resource (ADR 0007).
- It calls the API only through the client generated from the API's OpenAPI document
  (ADR 0004), registered by each host with the service-discovery address.
- It takes colours, typography, spacing and motion from the `defaults/design/` tokens as CSS
  custom properties in one stylesheet in `Components`, used from CSS isolation files.
  Components never hard-code a colour, font or size; a theme or dark mode swaps the property
  values, not the components.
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

## Consequences

### Positive

- One C# codebase and one component set serve browser, desktop and phone.
- Every UI starts, logs and is tested the same way, in the same AppHost as the API.
- A contract change breaks the UI build instead of the running app.
- A rebrand or dark mode is a token change, not a component sweep.

### Negative

- MAUI adds platform SDKs and workloads to the developer machine and CI, and its Aspire
  integration is in preview.
- iOS and Android runs need a dev tunnel to reach the local API.
- Platform services in the MAUI host are not covered by the Playwright suite and need their
  own tests.
- A component catalog is extra code to keep running.

## References

- [defaults/design/ style guide](../../design/README.md)
- [defaults/tech/ technology ratings](../../tech/technology-graph.md)
- [Blazor Hybrid with .NET MAUI](https://learn.microsoft.com/aspnet/core/blazor/hybrid/tutorials/maui-blazor-web-app)
- [ASP.NET Core Blazor CSS isolation](https://learn.microsoft.com/aspnet/core/blazor/components/css-isolation)
- [Aspire .NET MAUI integration](https://aspire.dev/integrations/frameworks/maui/)
- ADR 0002: Aspire, Configuration and Infrastructure
- ADR 0004: HTTP API
- ADR 0007: Observability and Resilience
- ADR 0010: Testing

Replaces: ADR 0011 (Centralized Frontend Styling Variables).
