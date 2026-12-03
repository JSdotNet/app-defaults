---
name: c4-containers
description: "Generate the C4 container level of a .NET repository's devbook model from its Aspire AppHost: start an isolated instance, describe its resources, map them through .devbook/arc42/c4/aspire-map.json, write .devbook/arc42/c4/generated/containers.dsl, stop the instance, and report what a person must decide. Use when: a c4-containers recipe names this skill, the containers fragment is missing or stale, or an AppHost resource was added, renamed or removed."
---

# C4 containers from the AppHost

Writes the containers fragment devbook's `c4-containers` procedure asks for. The mapping
format, report lines and exit codes are in [reference.md](reference.md).

## Workflow

1. **Find the AppHost**: the project that references `Aspire.Hosting.AppHost` or uses the
   Aspire SDK. With none, write nothing and report that this level has no source.
2. **Check the mapping**: `.devbook/arc42/c4/aspire-map.json` is a person's file, never
   generated. When it is missing, draft one from the AppHost's resource names, each entry
   with an `element` of `<system>.<container>` the workspace already declares, and stop for
   the person to review it.
3. **Run the level**, which starts an isolated instance, describes it, and always stops it:
   `dnx JSdotNet.AppDefaults.C4 --yes -- containers --apphost <AppHost.csproj>`.
   Add `--check` to compare without writing.
4. **Handle the exit code**: `0` done, `1` drift under `--check`, `2` a bad argument or an
   unreadable mapping, `3` the instance did not start or describe; fix the cause and rerun.
   Never edit `containers.dsl` by hand.
5. **Report** every stderr line: unmapped resources, containers with no description,
   folded resources that disagree, and mapping entries the AppHost no longer has. Each is a
   person's decision in `aspire-map.json`, not in the generated file.
