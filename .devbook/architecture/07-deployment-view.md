# 07. Deployment View

```meta
related: [".devbook/architecture/05-building-block-view.md"]
```

Nothing here runs as a service. Each deliverable ships to where its consumer fetches it:

| Deliverable | Ships as | Published by |
| --- | --- | --- |
| MCP server | NuGet package `JSdotNet.AppDefaults.Mcp`, run on demand with `dnx` | `publish-nuget.yml` on merge to `main`, when its source changed |
| C4 generator | NuGet package `JSdotNet.Generators.C4` | the same workflow |
| Domain packages | Seven NuGet packages, `JSdotNet.Results` to `JSdotNet.UnitOfWork` | the same workflow, when one of them changed |
| Hosting integration | NuGet package `JSdotNet.Aspire.Hosting` | the same workflow |
| Defaults | Raw files on GitHub `main`, read by the server at run time | the merge itself |
| Aspire config source and template | The repository at `main`, read by the Aspire CLI | the merge itself |
| Agent plugin | The repository's marketplace, installed by each host | the merge itself |

- `pr-check.yml` builds and tests every pull request with locked restore.
- `template-check.yml` scaffolds the template, then builds and tests the copy. It runs when the
  template changes, and daily because a new advisory can break it without a commit.
- `auto-merge.yml` merges a green, non-draft pull request. After a `GITHUB_TOKEN` merge it
  dispatches `publish-nuget.yml` itself.
- `GitVersion.yml` versions the packages.

`publish-nuget.yml` pushes with trusted publishing: no stored key, but a short-lived one from the
policy the nuget.org account `JSdotNet` holds for that workflow. The policy decides which ids the
key may push: its package glob must match the id, and its scope must allow new packages for a
first publish. Anything else is refused with a 403, so extend the policy before a new id ships.
