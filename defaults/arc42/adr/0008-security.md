---
title: "ADR 0008: Security"
date: 2026-11-25
status: Accepted
tags: [security, keycloak, authentication, authorization, oidc, oauth, jwt, pkce, zero-trust, policies, rate-limiting, audit, entra-id, adr]
---
# ADR 0008: Security

Users sign in at an external OpenID Connect provider, and every call is authorized again by named
policies, also between modules.

## Why

- An identity provider already does password hashing, recovery, MFA and breach response.
- Role strings spread over endpoints, internal calls trusted because they are in process, and records
  anyone can change by guessing an id are the usual authorization failures.
- With a fallback policy a forgotten attribute closes an endpoint instead of opening it.
- An anonymous endpoint without a limit invites abuse.

## Rejected

| Alternative | Why it lost |
|---|---|
| A credential store of our own | We would build and guard what a provider already has |
| `[Authorize(Roles = ...)]` in feature code | The rules end up spread over the endpoints |
| Trusting calls between modules | One compromised module could act for all others |
| Access tokens in the browser | A script on the page can read them |

## Consequences

- Every app depends on an identity provider being reachable, locally included; the local
  Keycloak resource removes the network dependency but its realm file must track the real
  provider's clients and claims.
- Resource-based checks add a lookup and a call to every handler that touches owned data.
- A browser app needs a backend-for-frontend to keep tokens out of script reach.

## How to apply

**Authentication: an external OIDC identity provider.**

- Users sign in at an external identity provider over OpenID Connect; apps store no passwords.
  The provider is the app's choice, recorded in its own ADR.
- APIs validate JWT bearer tokens in full: issuer, audience, lifetime and signing key. Partial
  validation is never configured. `Microsoft.Identity.Web` is used for Entra ID,
  `Microsoft.AspNetCore.Authentication.JwtBearer` and `.OpenIdConnect` for other providers.
- Public clients use the authorization code flow with PKCE. Access tokens are short-lived;
  refresh tokens never reach `localStorage`: a browser app uses a backend-for-frontend with
  `HttpOnly` cookies.
- Provider claims map to the app's own claim types in one place, so feature code never reads
  a provider-specific claim.
- The Aspire Entra ID integration (`Aspire.Hosting.Azure.EntraId`, preview) may set up the
  app registrations. It adds no authentication middleware, so the API still configures its own token validation and policies.
- **Local development.** An app whose provider is Keycloak, or that needs no tenant to run
  locally, runs Keycloak as an AppHost resource with the Aspire Keycloak hosting integration
  (`Aspire.Hosting.Keycloak`, preview): a stable port, the admin password as an Aspire
  parameter, and the realm, clients and test users imported from a realm file in the repo
  with `WithRealmImport`. The realm import is development-only and is not published by
  `aspire deploy`. The API keeps the standard handlers above with full validation;
  `RequireHttpsMetadata` is relaxed only in Development, and a deployed app sets its
  `Authority` explicitly.

**Authorization: zero trust, checked per call.**

- A fallback policy requires an authenticated user; an endpoint is anonymous only through an
  explicit `.AllowAnonymous()`.
- Authorization is expressed as named, claims-based policies registered in one place.
  `[Authorize(Roles = ...)]` and role strings in feature code are not used.
- Per-record access (ownership, tenancy) uses resource-based authorization through
  `IAuthorizationService` in the handler, returning `Forbidden` as a `Result` (ADR 0006).
- No implicit trust: a call between modules carries the caller's `ClaimsPrincipal` and is
  checked again. Background workers run under their own narrowly scoped identity, never an
  elevated ambient one.
- Every write and every denied attempt writes an audit record with who, what, the outcome and
  the trace id (ADR 0004).

**Rate limiting.** Every public or anonymous endpoint has an ASP.NET Core rate-limiting
policy, partitioned per client or user. Exceeding it returns 429 Problem Details (ADR 0007).

### Further reading

- [NIST SP 800-207 Zero Trust Architecture](https://csrc.nist.gov/pubs/sp/800/207/final)
- [Policy-based authorization in ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/authorization/policies)
- [Resource-based authorization](https://learn.microsoft.com/aspnet/core/security/authorization/resourcebased)
- [Rate limiting middleware](https://learn.microsoft.com/aspnet/core/performance/rate-limit)
- [Aspire.Hosting.Keycloak](https://www.nuget.org/packages/Aspire.Hosting.Keycloak)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-11-25 | Keycloak through Aspire for local development. | An app could not run without a tenant. |
| 2026-11-19 | An external OpenID Connect provider and zero-trust policies. | We keep no passwords, and no call is trusted for where it comes from. |
