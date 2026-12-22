---
title: "ADR 0001: Platform and Build"
date: 2026-12-20
status: Accepted
tags: [dotnet, csharp, global-json, build, analyzers, editorconfig, warnings-as-errors, adr]
---
# ADR 0001: Platform and Build

The app runs on the newest GA .NET release and its C# version, STS releases included, and builds
with one policy in which every warning is an error.

## Why

- An STS release gets the same 24 months of support as an LTS, counted from the next release, so
  staying on the LTS buys no support time and delays language features by a year.
- One build policy stops a new warning in CI instead of on `main`.

## Rejected

| Alternative | Why it lost |
|---|---|
| Stay on the newest LTS | Both reach end of support at the same time, and features arrive a year later |
| Preview language or runtime features | They change between releases and can disappear |
| Warnings as errors only in CI | A warning is then found after the push instead of while writing the code |

## Consequences

- One major upgrade per year instead of one per two years.
- An analyzer or SDK update can break the build until it is fixed, so it lands in its own `chore:`
  pull request.

## How to apply

**Runtime.** The app follows the newest GA .NET release, STS included: today .NET 11 and
C# 15. The repository moves within three months of GA. `global.json` pins the SDK with
`"rollForward": "latestFeature"`. The C# language version is the SDK default.

**Build policy**, set once in the root `Directory.Build.props`, which every folder inherits
([ADR 0002](0002-package-management.md#build-file-inheritance)):

```xml
<AnalysisLevel>latest</AnalysisLevel>
<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors>
<WarningsAsErrors>$(WarningsAsErrors);CS8509</WarningsAsErrors>
```

- One root `.editorconfig` holds every style and analyzer severity; no nested ones.
- `TreatWarningsAsErrors` is always on, in every configuration. A non-exhaustive `switch`
  (CS8509) is listed by name, because it is the one warning another decision depends on: the
  exhaustive match on [`Result<T>`](../building-blocks/results.md) ([ADR 0007](0007-application-layer.md)).
- The [pull request pipeline](../building-blocks/ci-cd-pipeline.md) builds with this same policy.
- Aspire's analyzers are part of the build like any other; an obsolete Aspire API fails it
  (ADR 0004).

### Further reading

- [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)
