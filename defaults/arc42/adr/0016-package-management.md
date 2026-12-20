---
title: "ADR 0016: Package Management"
date: 2026-12-20
status: Accepted
tags: [central-package-management, nuget, publish-age, lock-files, directory-build-props, msbuild, dotnet, adr]
---
# ADR 0016: Package Management

Central Package Management: every package version is pinned once at the repository root, locked per
project, and chosen only after it has been public for 72 hours, our own packages excepted.

## Why

- Versions that drift between projects, and transitive packages nobody pinned, make every upgrade
  harder.
- A hijacked or broken package is usually found within days of its release, so a version that has aged
  is a safer choice.
- Projects inherit versions and build policy from the root, so a new project is right without copying
  anything.

## Rejected

| Alternative | Why it lost |
|---|---|
| A version per project file | The same package ends up at several versions |
| Floating versions (`1.2.*`) | Two restores of one commit can differ |
| No minimum age, only vulnerability scans | A scan finds a bad release after it has been restored |

## Consequences

- The publish-age delay holds back an urgent security fix from `dotnet package update`, even
  with `--vulnerable`, until it ages; pinning the fixed version by hand bypasses it.
- The publish age protects the choice of a version, not every restore; it is no substitute
  for reviewing a pin change.
- Our own packages have no such delay, so their protection is the pipeline that publishes them.
- Transitive pinning puts every package's pin in every lock file, so a Dependabot NuGet
  update needs a workflow and a `LOCKFILE_TOKEN` secret to regenerate them all.
- A nested `Directory.Build.props` without the import drops the build policy without a warning.

## How to apply

### Central versions

Every version lives in the root `Directory.Packages.props`, with `CentralPackageTransitivePinningEnabled` on and
`RestorePackagesWithLockFile` committing a `packages.lock.json` per project. Versions are
exact; floating versions (`1.2.*`) are never used.

### Publish age

The root `nuget.config` sets NuGet's minimum publish age (NuGet 8.0, .NET SDK 11.0.100) on its one source:

```xml
<packageSources>
  <clear />
  <add key="nuget.org" value="https://api.nuget.org/v3/index.json" minPublishAgeHours="72" />
</packageSources>
<minPublishAgeExceptions>
  <package pattern="JSdotNet.*" /> <!-- our own packages -->
</minPublishAgeExceptions>
```

`dotnet package add` and `dotnet package update` then never pick a version younger than 72
hours, our own packages excepted, and restore of a floating version fails with NU1020. Restore
does not check the age of an exact version, transitive ones included, so the setting only guards the moment a version is
chosen; the pin in `Directory.Packages.props` and its reviewed `chore:` pull request guard the
rest. A source redefined in another `nuget.config` without the attribute drops back to 0.

**Our own packages are the exception.** The delay guards against a hijacked or broken release by
someone else. A package we publish ourselves has passed our own pipeline, so waiting adds nothing.
Each id prefix we own gets one `<package>` pattern: `JSdotNet.*`, and the app's own `Company.*` when it
publishes packages. List only a prefix that is reserved on nuget.org, because a stranger can publish
under any other.

### Build file inheritance

Versions and build policy live in two files at the repository root, and every project inherits both.
MSBuild reads only the **nearest** `Directory.Build.props` and the nearest `Directory.Packages.props`
above a project, and stops there. A nested file therefore replaces the root one unless it imports it:

```text
Company.Product/
├── Directory.Packages.props      # every version, the only one in the repository
├── Directory.Build.props         # build policy for every project (ADR 0001)
├── src/                          # no nested file: inherits the root
├── tests/Directory.Build.props   # imports the root, adds what only tests need
└── scripts/Directory.Build.props # imports the root, turns lock files off (ADR 0017)
```

```xml
<!-- tests/Directory.Build.props -->
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
</Project>
```

- The import is the first line of a nested file, so what follows it overrides the root on purpose.
- A nested file only adds. It never switches off the root's warnings or analyzers.
- `Directory.Packages.props` is never nested: two would mean two versions of one package.
- A project file holds only what is its own, and never a version.

### Lock files

- CI restores with `--locked-mode`, so a lock file that does not match fails the build.
- A Dependabot NuGet pull request regenerates every lock file before its checks run, because
  Dependabot rewrites only the direct consumers' and leaves the transitive pins stale (NU1004):
  [Pipeline: lock files on NuGet updates](../building-blocks/pipeline.md#lock-files-on-nuget-updates).

### Further reading

- [Central Package Management](https://learn.microsoft.com/nuget/consume-packages/central-package-management)
- [Minimum package publish age](https://learn.microsoft.com/nuget/consume-packages/minimum-package-publish-age)
- [Customize the build by folder](https://learn.microsoft.com/visualstudio/msbuild/customize-by-directory)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Split from ADR 0001; our own packages skip the publish age; build file inheritance written down. | A concern of its own, and the delay adds nothing to a package we publish. |
| 2026-11-19 | Central Package Management with lock files and a minimum publish age. | Versions drifted, and brand-new versions are a supply-chain risk. |
