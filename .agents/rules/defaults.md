---
name: defaults
description: Taxonomy, front matter and index rules for the guidance documents under defaults/.
paths:
  - "defaults/arc42/**"
  - "defaults/ai/**"
  - "defaults/tech/**"
  - "defaults/index.json"
---

# Defaults documents

Every doc opens with front matter carrying `title`, `date`, `status` and `tags`. Update `date`
on a meaningful content change, not on a typo, grammar, or formatting-only edit.

## Taxonomy

| Folder | Holds | `category` |
|---|---|---|
| `defaults/arc42/adr/`, `09-architecture-decisions.md` | ADRs, and the chapter indexing them | `adrs` |
| `defaults/arc42/02-constraints.md`, `04-solution-strategy.md`, `07-deployment-view.md`, `08-crosscutting-concepts.md` | arc42 chapters on givens, approach, deployment and crosscutting concepts | `designs` |
| `defaults/arc42/05-building-block-view.md`, `building-blocks/` | The one solution structure, and a page per building block | `structures` |
| `defaults/ai/` | Instruction-file setup and skill authoring | `ai` |
| `defaults/ai/config/` | One standard configuration file per doc, named `<file>.md` | `config` |
| `defaults/ai/procedures/` | Recipe variants for devbook's evidence procedures, named `<procedure>-<variant>.md`, front matter carrying devbook's `name`, `description` and `goal` verbatim beside the four keys above | `ai` |
| `defaults/tech/` | Technology ratings: `technology-graph.md` plus one file per layer | `tech` |

- **ADRs** — `NNNN-title.md`, numbered sequentially; title `ADR NNNN: Concise Title`;
  `status` is Proposed, Accepted, Deprecated, or Superseded by NNNN; sections Context,
  Decision, Consequences (Positive/Negative), References, and a row in
  `09-architecture-decisions.md`. Rewrite an ADR in place when its
  decision changes; git keeps the old text. When two ADRs overlap, merge them into one; the
  absorbed number is retired, never reused, and
  [09-architecture-decisions.md](../../defaults/arc42/09-architecture-decisions.md) maps it to the ADR that absorbed it.
  Write the decision in present tense and justify it rather than restating the context.
- **arc42 chapters** — named `NN-chapter-name.md` after the arc42 chapter they fill; one
  answer per concern, no variants. `workspace.dsl` beside them is the C4 seed and is not
  indexed.
- **Building blocks** — only a part pulled in whole rather than written per module (today the
  pipeline), per devbook's "Building block or bounded context". A part every app writes keeps
  its code shell and rules in the ADR that decides it, or in a chapter `08` section when it
  cuts across modules; `05` maps each part to that home.
- **Technology ratings** — devbook's `tech/` shape without `meta` blocks: one
  `## <Technology>` chapter per technology with its rating (`adopted` or `hold`), version,
  depends-on links and the ADR behind it. An ADR changes first; `tech/` records the outcome,
  and `technology-graph.md`'s graph changes in the same edit.
- **Recommendations** — prescriptive, stable, narrowly scoped guidance; link the originating
  ADR where one exists.

## `defaults/index.json`

The one document registry the `jsdotnet-app-defaults` MCP server reads, every category in one
catalog. Without it the server falls back to directory traversal.
Whenever you add, modify, or remove a file under `defaults/`, update it in the same change:
one entry per markdown file with `id` (the file name without `.md`, unique across the index),
`title` and `tags` from the front matter, a one-sentence `description` of what the doc decides
or prescribes, `category` from the table above, and `relativePath` relative to `defaults/`.
Update the `generated` timestamp.

```json
{
  "id": "0001-platform-and-build",
  "title": "ADR 0001: Platform and Build",
  "description": "Follows the newest GA .NET release, pinned in global.json, with Central Package Management.",
  "category": "adrs",
  "relativePath": "arc42/adr/0001-platform-and-build.md",
  "tags": ["dotnet", "adr"]
}
```
