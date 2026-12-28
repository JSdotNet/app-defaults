# AI Adoption Map

```meta
rating: trial
index: root
type: adoption-map
```

How this repository is developed with AI. What it ships to other repositories' agents is
the product, in `.devbook/architecture/`: the server, the plugin and the defaults. This folder records
only how the work here gets done.

**Files**

| File | Covers |
| --- | --- |
| [01-author.md](01-author.md) | Before the pull request: a change written and checked in an agent session. |
| [02-deliver.md](02-deliver.md) | From the pull request on: opening it, the CI gate, merging and publishing. |

**Adoption Picture**

```mermaid
graph LR
  decide --> specify --> code --> verify --> pr((pull request)) --> integrate --> release --> operate --> decide
  subgraph layers[Underneath the path]
    thread[thread]
    upkeep[upkeep]
    harness[harness]
  end
  session[Agent Session per Worktree] --- code
  session --- verify
  dogfood[Defaults Served While Editing] --- specify
  dogfood --- code
  rules[Instructions Wrapped per Host] --- harness
  prskill[Pull Request through pr-jsdotnet] --- integrate
  copilotapp[Copilot CI Follow-Up] --- integrate
  session -->|the change| prskill
  classDef stage fill:#fff,stroke:#333,color:#333;
  classDef adopted fill:#cde7c9,stroke:#3c7a35,color:#1c3a19;
  classDef trial fill:#fff1c2,stroke:#b58a00,color:#4a3800;
  classDef candidate fill:#e6e6e6,stroke:#7a7a7a,color:#333;
  class decide,specify,code,verify,integrate,release,operate,thread,upkeep,harness stage;
  class session,dogfood,rules,prskill adopted;
  class copilotapp candidate;
```

`decide`, `release` and `operate` hold no usage: a person picks the work, a release is the
publish workflow on merge, and nothing here runs in production. `thread` and `upkeep` are empty
because no chapter keeps the spec level with the code or runs on a schedule yet.

**How to Read It**

`rating` reuses the `tech/` ladder and rates a way of working, not a tool. Each chapter's `date`
is the day its rating was set. To add a practice, write its `##` chapter in the file where it
reads best and attach its node above in the same change.
