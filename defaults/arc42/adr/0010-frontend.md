---
title: "ADR 0010: Frontend"
date: 2026-12-23
status: Accepted
tags: [frontend, ui, contracts, typed-client, blazor, blazor-server, blazor-webassembly, static-ssr, static-site, maui, blazor-hybrid, razor-class-library, render-modes, interactive-auto, design-tokens, css-variables, openapi, component-catalog, aspire, adr]
---
# ADR 0010: Frontend

The UI is Blazor: one component library, hosted in the pattern the app's users need — a Blazor Web App
rendered on the server, in WebAssembly or in both (Auto), a static site, or .NET MAUI Blazor Hybrid for desktop and
phone.

## Why

- Writing the UI twice, in two languages, doubles the components, the tests and the places the style
  guide can drift.
- The team builds in C#, and the API contract is already a .NET artifact: the UI references each module's
  `.Contracts`, the same command, query and response records and validation attributes the API uses, so
  a contract change breaks the UI build instead of the running app, and a form checks what the API checks.
- Apps differ in where they run: an internal tool is always online, a public site has no server state, a
  phone app works offline. One component library serves each through the host that fits, so a second
  host is added, not rewritten.
- Hard-coded colours and sizes drift from the project's style guide; with tokens a rebrand or dark mode
  is one change.

## Rejected

| Alternative | Why it lost |
|---|---|
| React with Vite and Tailwind | A second language and toolchain beside C# |
| Angular, Vue or Svelte | The same second language and toolchain |
| A native MAUI UI beside the web UI | Every page is written and tested twice |
| One host pattern for every app | A static site would carry a server, and a phone app would need the network |
| A client generated from the OpenAPI document | It generates copies of records the UI can reference, and the copies lose their validation attributes |

## Consequences

- Components must work in every render mode their hosts use: no JavaScript interop while prerendering,
  and no server-only service injected into a component that may run in WebAssembly.
- WebAssembly downloads the runtime on the first visit, and its code and configuration are public.
- An Auto page runs in two runtimes, so it carries the constraints and the failures of both, and its
  end-to-end test covers the first visit and a return visit.
- MAUI adds platform SDKs and workloads to the developer machine and CI, and its Aspire
  integration is in preview.
- iOS and Android runs need a dev tunnel to reach the local API.
- Platform services in the MAUI host are not covered by the Playwright suite and need their
  own tests.
- A component catalog is extra code to keep running.

## How to apply

### Host patterns

Every pattern hosts the same `Company.Product.App.Components` library; the app picks the patterns its
users need and records the pick in its chapter `04`.

| Pattern | Project | Renders | Reaches the modules | Live updates | Fits |
|---|---|---|---|---|---|
| **Server** | `Company.Product.App.Web` | `InteractiveServer`: components run on the server, the browser holds a circuit | The module's typed client, over HTTP | The circuit re-renders when a [change notice](0008-messaging.md#to-the-frontend) arrives | An internal or line-of-business app, always online, with a small number of users |
| **WebAssembly** | `Company.Product.App.Web` with `Company.Product.App.Web.Client` | `InteractiveWebAssembly`: components run in the browser after prerendering | The typed client, through the Web host as a backend for frontend that holds the token | A SignalR client on the change hub | A public app, many users, offline-tolerant pages, no server memory per user |
| **Auto** | `Company.Product.App.Web` with `Company.Product.App.Web.Client` | `InteractiveAuto`: the first visit runs on a circuit while the runtime downloads, later visits run in WebAssembly | The typed client, through the Web host as a backend for frontend that holds the token, in either runtime | A SignalR client on the change hub | A public app whose first page must respond at once and whose users come back, which pays for two runtimes |
| **Static site** | `Company.Product.App.Web` | Static server rendering, no interactive render mode; published as static files | Nothing at run time: content is read at build time | None | A marketing, documentation or personal site |
| **Desktop and phone** | `Company.Product.App.Maui` | A `BlazorWebView` in .NET MAUI Blazor Hybrid, on Windows, macOS, iOS and Android | The typed client; a local-first app hosts its modules in process over a local database | A SignalR client, or the in-process change signal of a local-first app | An app that ships to a store, needs device services or works offline |

- One Web host serves the Server, WebAssembly and Auto patterns, set per page with `@rendermode`; the app's
  default is the first pattern it picked, and a page that differs says so.
- The Static site pattern adds no interactive render mode at all, so nothing in it needs a circuit or a
  WebAssembly runtime. A form posts with enhanced navigation.
- An Auto page meets the rules of both runtimes: it reaches the modules through the typed client even on
  the server, so the same call works once it moves to WebAssembly.
- A WebAssembly or Auto page never holds an access token: the Web host forwards its calls with the user's token
  ([ADR 0011](0011-security.md)).

### Projects

The UI lives under `src/App/`, never in a module's Api project:

| Project | Holds | When |
|---|---|---|
| `Company.Product.App.Components` | A Razor Class Library: every page, component and layout, the design tokens stylesheet, a typed client per module over its `.Contracts`, and the component catalog | Always |
| `Company.Product.App.Web` | A Blazor Web App that hosts the components in the browser | The Server, WebAssembly, Auto or Static site pattern |
| `Company.Product.App.Web.Client` | The WebAssembly project of the Web host | The WebAssembly or Auto pattern |
| `Company.Product.App.Maui` | A .NET MAUI Blazor Hybrid app that hosts the same components in a `BlazorWebView` | The Desktop and phone pattern |

The hosts stay thin: routing, render modes, authentication wiring and platform services behind
interfaces the components declare. A page or component in a host project is a defect; it moves into
`Components` so every host gets it.

#### A typed client

```csharp
// Company.Product.Orders.Contracts: shared by the Api and the UI
public static class OrdersRoutes
{
    public const string Submit = "/orders/{id:guid}/submit";
    public static string SubmitFor(Guid id) => $"/orders/{id}/submit";
}

// Company.Product.App.Components/Clients/OrdersClient.cs
public sealed class OrdersClient(HttpClient http)
{
    public async Task<Result<SubmitOrderResponse>> SubmitAsync(SubmitOrderCommand command, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(OrdersRoutes.SubmitFor(command.OrderId), command, ct);
        return await response.ToResultAsync<SubmitOrderResponse>(ct); // Problem Details become a Failure
    }
}
```

- A use case the UI calls keeps its command, query and response in the module's `.Contracts`
  ([ADR 0004](0004-solution-structure.md#naming)); the endpoint maps the same route constant.
- The client holds no logic: one method per use case, the call and the mapping of the answer.

### Rules

- Every host runs as an Aspire resource in the AppHost (ADR 0003): the Web host with
  `AddDotnetProject` and `.WithBrowserLogs()`; the MAUI host with `AddMauiProject` and one
  device per target platform, reaching the API through a dev tunnel on iOS and Android.
- The MAUI host references `Company.Product.MauiServiceDefaults`, created with
  `dotnet new maui-aspire-servicedefaults`, so it gets service discovery, resilience and
  telemetry like every other resource (ADR 0012).
- Forms check a domain rule with `[Rule<T>]` of `JSdotNet.Validation`, the same rule the
  command carries, and `JSdotNet.Validation.Blazor` shows its error on the field
  ([Validation](../building-blocks/validation.md)), so a form never copies one.
- Components call the API only through a thin typed client per module in `Components`: `HttpClient` with
  the module's `.Contracts` records and route constants, turning a Problem Details answer into a
  `Failure`. No model is copied or generated into the UI. Each host registers the clients with the
  service-discovery address ([ADR 0009](0009-http-api.md#clients)).
- Components take colours, typography, spacing and motion from the project's design tokens, kept in
  its `.devbook/design/`, as CSS custom properties in one stylesheet in `Components`, used
  from CSS isolation files. Components never hard-code a colour, font or size; a theme or
  dark mode swaps the property values, not the components.
- The component catalog is a page in `Components` that shows every shared component in
  isolation, styled by the tokens; the Web host routes it in Development only.
- The Playwright suite (ADR 0014) covers the UI end to end through the Web host. Because every
  host renders the same components, that covers MAUI too, except its platform services.

```css
/* Components/wwwroot/tokens.css, loaded by every host as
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
- [ASP.NET Core Blazor render modes](https://learn.microsoft.com/aspnet/core/blazor/components/render-modes)
- [Blazor Hybrid with .NET MAUI](https://learn.microsoft.com/aspnet/core/blazor/hybrid/tutorials/maui-blazor-web-app)
- [ASP.NET Core Blazor CSS isolation](https://learn.microsoft.com/aspnet/core/blazor/components/css-isolation)
- [Aspire .NET MAUI integration](https://aspire.dev/integrations/frameworks/maui/)
