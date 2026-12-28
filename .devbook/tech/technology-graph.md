# Technology Graph

```meta
rating: adopted
index: root
```

The technologies this repository's own code is built with: the MCP server, the C4 generator,
the domain packages, the Aspire hosting integration and their tooling. The ratings in `defaults/tech/` are the
product's content, the defaults every app starts from, and are not repeated here.

## Layers

| File | Covers |
| --- | --- |
| [shared.md](shared.md) | The .NET platform and the formats every block shares. |
| [server.md](server.md) | The MCP server and its library. |
| [generator.md](generator.md) | The `jsdotnet-c4` generator. |
| [domain.md](domain.md) | The domain packages and their analyzers. |
| [aspire.md](aspire.md) | The hosting integration the Aspire config source ships. |
| [tooling.md](tooling.md) | Tests, CI, versioning and the AI hosts. |

## Graph

```mermaid
graph LR
  dotnet[.NET 11] --> csharp[C#]
  mcpsdk[MCP C# SDK] --> dotnet
  mcpsdk --> mcp[Model Context Protocol]
  hosting[Microsoft.Extensions.Hosting] --> dotnet
  cache[Microsoft.Extensions.Caching.Memory] --> dotnet
  roslyn[Roslyn Workspaces] --> dotnet
  roslyn --> msbuild[MSBuild Workspaces]
  compiler[Roslyn Compiler] --> csharp
  validation[Microsoft.Extensions.Validation] --> dotnet
  forms[Blazor Forms] --> dotnet
  efcore[Entity Framework Core] --> dotnet
  xunitext[xUnit v3 Extensibility] --> dotnet
  structurizr[Structurizr DSL]
  aspirehosting[Aspire.Hosting] --> dotnet
  aspiredb[Aspire database integrations] --> aspirehosting
  aspiremonitoring[Aspire Azure monitoring integrations] --> aspirehosting
  xunit[xUnit v3] --> mtp[Microsoft Testing Platform]
  coverage[Microsoft.Testing.Extensions.CodeCoverage] --> mtp
  mtp --> dotnet
  actions[GitHub Actions]
  gitversion[GitVersion]
  claude[Claude Code] --> mcp
  copilot[GitHub Copilot] --> mcp
```

## Reading It

Ratings use devbook's ladder: `candidate`, `trial`, `adopted`, `hold`, `retired`. An edge is a
`depends-on` field. Versions follow `Directory.Packages.props` and `global.json`; a version
moves there first and here in the same change.
