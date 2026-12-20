---
title: "ADR 0017: Scripts"
date: 2026-12-20
status: Accepted
tags: [scripts, file-based-apps, powershell, automation, csharp, dotnet, adr]
---
# ADR 0017: Scripts

Repository automation is a script in `scripts/`: PowerShell when it strings commands together, a C#
file-based app when it holds logic.

## Why

- Most automation is a few calls to `git`, `gh`, `dotnet` or `aspire`. PowerShell says that in fewer
  lines than C#.
- Logic needs types, packages and a debugger. A C# file-based app has them, in the language and with the
  package versions of the app.
- PowerShell 7 runs the same on Windows, macOS and the Linux agents of CI, so one script serves all.

## Rejected

| Alternative | Why it lost |
|---|---|
| C# for every script | A three-command script becomes a program around `Process.Start` |
| PowerShell for every script | Larger scripts lose type checking, and it is a second place for logic |
| Bash | It needs a separate shell on Windows |
| A console project per script | A project file and a solution entry for one file |

## Consequences

- Two script languages to read, so the table below decides and not taste.
- A PowerShell script that grows has to be rewritten in C#.
- Every machine and CI agent needs PowerShell 7 beside the .NET SDK.

## How to apply

| The script | Written in | Run with |
|---|---|---|
| Runs commands in order, passes their output on, sets a few variables | PowerShell 7: `scripts/<verb-noun>.ps1` | `pwsh scripts/<verb-noun>.ps1` |
| Parses or transforms data, calls an API, needs a NuGet package, or has branches worth a test | C# file-based app: `scripts/<verb-noun>.cs` | `dotnet run scripts/<verb-noun>.cs` |

**Both.**

- One file per task, named `verb-noun`, flat in `scripts/`. A task never has a version in each language.
- A script takes parameters, never edits to its source, and returns a non-zero exit code on failure.
- It runs the same on a laptop and in CI. A workflow step longer than a few lines calls a script.
- It holds no secret ([ADR 0002](0002-aspire-configuration-and-infrastructure.md)).
- A routine development action on a running app, such as a database reset, is an AppHost command
  ([AppHost](0002-aspire-configuration-and-infrastructure.md#apphost)), not a script.

**PowerShell** targets PowerShell 7, never Windows PowerShell 5.1, and stops at the first error, also one
from a native command:

```powershell
#Requires -Version 7.4
param([Parameter(Mandatory)][string] $Environment)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

dotnet build --configuration Release
aspire deploy --environment $Environment
```

**C#** declares its packages with `#:package`, version-less when `Directory.Packages.props` lists them
([ADR 0016](0016-package-management.md)), and is never added to the solution.
`scripts/Directory.Build.props` imports the root file and turns lock files off.

### Further reading

- [File-based apps](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps)
- [PowerShell preference variables](https://learn.microsoft.com/powershell/module/microsoft.powershell.core/about/about_preference_variables)

## History

| Date | Change | Why |
| --- | --- | --- |
| 2026-12-20 | Split from ADR 0001; PowerShell 7 joins C# for scripts that only run commands. | It was already used in practice, and it is shorter for that job. |
| 2026-11-19 | C# file-based apps only. | One language for apps and scripts. |
