---
title: "Testing Technologies"
date: 2026-12-20
status: Accepted
tags: [tech, ratings, testing, xunit, nsubstitute, nsubstitute-analyzers, bogus, bunit, code-coverage, faketimeprovider, testcontainers, netarchtest, playwright, microsoft-playwright, aspire-hosting-testing, moq]
---
# Testing Technologies

The test frameworks, doubles, data builders and runners behind the unit, architecture,
integration and E2E tests. Ratings and layers: [technology-graph.md](technology-graph.md).

## xUnit v3 on Microsoft Testing Platform

- **Rating:** adopted · **Version:** 4.0.3 (`xunit.v3`)
- **Depends on:** [.NET](shared.md#net)
- **Used for:** unit, architecture and integration tests.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## NSubstitute

- **Rating:** adopted · **Version:** 6.2.0
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** test doubles in unit tests.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## NSubstitute.Analyzers.CSharp

- **Rating:** adopted · **Version:** 1.0.17
- **Depends on:** [NSubstitute](#nsubstitute)
- **Used for:** failing the build on a wrong NSubstitute call, such as substituting a member that is
  not virtual.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## Moq

- **Rating:** hold
- **Used for:** nothing in a new app; NSubstitute replaces it.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## Bogus

- **Rating:** adopted · **Version:** 35.6.5
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** test-data builders.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## bUnit

- **Rating:** adopted (`bunit`)
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform),
  [Blazor](web.md#blazor)
- **Used for:** component tests: one Blazor component rendered in memory, without a browser.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## Microsoft.Testing.Extensions.CodeCoverage

- **Rating:** adopted
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** collecting line coverage, reported as a trend and never a gate.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## FakeTimeProvider

- **Rating:** adopted · **Version:** 11.0.0 (`Microsoft.Extensions.TimeProvider.Testing`)
- **Depends on:** [.NET](shared.md#net)
- **Used for:** controlling time in tests in place of the injected `TimeProvider`.
- **Why:** [ADR 0006](../arc42/adr/0006-application-layer.md), [ADR 0010](../arc42/adr/0010-testing.md).

## Testcontainers

- **Rating:** adopted · **Version:** 4.17.0
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** real dependencies in throwaway containers for integration tests on
  `WebApplicationFactory` (`Microsoft.AspNetCore.Mvc.Testing`).
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## NetArchTest

- **Rating:** adopted · **Version:** 1.3.2 (`NetArchTest.Rules`)
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** architecture tests that enforce the module and folder boundaries.
- **Why:** [ADR 0003](../arc42/adr/0003-solution-structure.md), [ADR 0010](../arc42/adr/0010-testing.md).

## Aspire testing

- **Rating:** adopted · **Version:** 17.0.0 (`Aspire.Hosting.Testing`), matching [Aspire](tooling.md#aspire)
- **Depends on:** [Aspire](tooling.md#aspire),
  [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** starting the AppHost with `DistributedApplicationTestingBuilder` in the E2E
  suite; never in integration tests.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md).

## Playwright for .NET

- **Rating:** adopted (`Microsoft.Playwright`)
- **Depends on:** [xUnit v3 on Microsoft Testing Platform](#xunit-v3-on-microsoft-testing-platform)
- **Used for:** driving the browser in the E2E suite.
- **Why:** [ADR 0010](../arc42/adr/0010-testing.md), which also lists what is on watch.
