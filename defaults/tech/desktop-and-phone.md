---
title: "Desktop and Phone Technologies"
date: 2026-12-21
status: Accepted
tags: [tech, ratings, frontend, ui, maui, blazor-hybrid, desktop, mobile]
---
# Desktop and Phone Technologies

The desktop and phone host under `src/App/`, rendering the shared Blazor components from
[web.md](web.md) natively ([ADR 0010](../arc42/adr/0010-frontend.md)). Ratings and layers:
[technology-graph.md](technology-graph.md).

## .NET MAUI Blazor Hybrid

- **Rating:** adopted · **Version:** 11.0
- **Depends on:** [Blazor](web.md#blazor)
- **Used for:** the desktop and phone host `Company.Product.App.Maui`, rendering the shared
  components in a `BlazorWebView`, added to the AppHost with `AddMauiProject` from
  `Aspire.Hosting.Maui` (preview), with `Aspire.Hosting.DevTunnels` for iOS and Android.
- **Why:** [ADR 0010](../arc42/adr/0010-frontend.md).
