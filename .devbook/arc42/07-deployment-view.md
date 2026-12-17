# 07. Deployment View

```meta
related: [".devbook/arc42/05-building-block-view.md"]
```

Nothing here runs as a service. Each deliverable ships to where its consumer fetches it:

| Deliverable | Ships as | Published by |
| --- | --- | --- |
| MCP server | NuGet package `JSdotNet.AppDefaults.Mcp`, run on demand with `dnx` | `publish-nuget.yml` on merge to `main`, when its source changed |
| C4 generator | NuGet package `JSdotNet.Generators.C4` | the same workflow |
| Domain packages | Five NuGet packages, `JSdotNet.Results` to `JSdotNet.Validation.Blazor` | nothing yet: CI packs them and keeps them as a workflow artifact |
| Hosting integration | NuGet package `JSdotNet.AppDefaults.Hosting` | the same workflow |
| Defaults | Raw files on GitHub `main`, read by the server at run time | the merge itself |
| Aspire config source and template | The repository at `main`, read by the Aspire CLI | the merge itself |
| Agent plugin | The repository's marketplace, installed by each host | the merge itself |

`pr-check.yml` builds and tests every pull request with locked restore; `auto-merge.yml`
merges a green, non-draft pull request and, after a `GITHUB_TOKEN` merge, dispatches
`publish-nuget.yml` itself. `GitVersion.yml` versions the packages.
