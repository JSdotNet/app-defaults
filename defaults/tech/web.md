---
title: "Web Technologies"
date: 2026-12-06
status: Accepted
tags: [tech, ratings, frontend, ui, blazor, maui, blazor-hybrid]
---
# Web Technologies

The UI under `src/App/`: one Razor Class Library of components, hosted by Blazor in the
browser and by .NET MAUI Blazor Hybrid on desktop and phone
([ADR 0009](../arc42/adr/0009-frontend.md)). Ratings and layers:
[technology-graph.md](technology-graph.md).

## Blazor

- **Rating:** adopted · **Version:** 11.0
- **Depends on:** [ASP.NET Core Minimal APIs](backend.md#aspnet-core-minimal-apis)
- **Used for:** the shared components in `Company.Product.App.Components` and the web host
  `Company.Product.App.Web`, added to the AppHost with `AddDotnetProject`; design tokens arrive
  as CSS custom properties used from CSS isolation files.
- **Why:** [ADR 0009](../arc42/adr/0009-frontend.md).

## .NET MAUI Blazor Hybrid

- **Rating:** adopted · **Version:** 11.0
- **Depends on:** [Blazor](#blazor)
- **Used for:** the desktop and phone host `Company.Product.App.Maui`, rendering the shared
  components in a `BlazorWebView`, added to the AppHost with `AddMauiProject`.
- **Why:** [ADR 0009](../arc42/adr/0009-frontend.md).

## React, Angular, Vue and Svelte

- **Rating:** hold
- **Used for:** nothing in a new app, nor their toolchains (Vite, Tailwind).
- **Why:** they are not frontend options ([ADR 0009](../arc42/adr/0009-frontend.md)).
