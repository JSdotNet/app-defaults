---
title: "Web Technologies"
date: 2026-12-20
status: Accepted
tags: [tech, ratings, frontend, ui, blazor]
---
# Web Technologies

The web UI under `src/App/`: one Razor Class Library of Blazor components, hosted in the
browser ([ADR 0010](../arc42/adr/0010-frontend.md)). The same components run on desktop and
phone through [desktop-and-phone.md](desktop-and-phone.md). Ratings and layers:
[technology-graph.md](technology-graph.md).

## Blazor

- **Rating:** adopted · **Version:** 11.0
- **Depends on:** [ASP.NET Core Minimal APIs](backend.md#aspnet-core-minimal-apis)
- **Used for:** the shared components in `Company.Product.App.Components` and the web host
  `Company.Product.App.Web`, added to the AppHost with `AddDotnetProject`, in the render mode of the
  app's host pattern: interactive server, WebAssembly (with `Company.Product.App.Web.Client`) or
  static server rendering for a static site; design tokens arrive as CSS custom properties used from
  CSS isolation files.
- **Why:** [ADR 0010](../arc42/adr/0010-frontend.md).
