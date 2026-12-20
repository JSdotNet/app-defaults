# JSdotNet.Domain.Testing

Proves the named rules of [`JSdotNet.Domain`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md) in xUnit v3.

```powershell
dotnet add package JSdotNet.Domain.Testing
```

Take it in a test project beside `xunit.v3`, on the same version of xUnit v3. The coverage gate
reads the rule catalog the `JSdotNet.Domain` package generates in the project that declares the
rules.

## Proving the rules

`JSdotNet.Domain.Testing` proves a rule load-bearing in the ordinary xUnit v3 run, with no
mutation tool. A `[ProofFact("<rule-id>")]` test runs as two cases, both with the trait `proves` set to the id:

- `[rule on]` — the test as written.
- `[proof: rule off]` — the test with the rule knocked out, in the `Rule knockouts` collection,
  which never runs in parallel. It runs the test with the rule on first, then off, and reports a
  verdict as its result message. Only PROVEN passes.

| Rule on | Rule off | Verdict |
| --- | --- | --- |
| passes | fails on an assertion, the rule evaluated | PROVEN |
| passes | passes | VACUOUS |
| fails | — | BROKEN |
| passes | fails, the rule never evaluated | MISWIRED |
| passes | fails on an unexpected exception | INCONCLUSIVE |

```csharp
[ProofFact("work.task.status-lifecycle")]
public void Should_RefuseTheMove_When_DoneGoesBackToDraft()
{
    var task = Tasks.InStatus(EntryStatus.Done);

    var result = task.ChangeStatus(EntryStatus.Draft);

    Assert.True(result is Failure { Error.Code: "work.task.status-lifecycle" });
    Assert.Equal(EntryStatus.Done, task.Status);
}

// Fails while a rule the domain assembly declares has no [ProofFact] here.
public sealed class WorkRulesAreProved() : RuleCoverageGate(typeof(TaskItem).Assembly);
```

A gate answers for every rule its assembly declares. Where one assembly's rules are proved in
more than one test project, or move onto the rules a step at a time, a gate overrides
`Covers(RuleDescriptor)` to hold only its share.

`RuleKnockout.Disable(rule)` is the knockout itself: it writes the rule's private field through
`UnsafeAccessor` and restores it when disposed, so shipped code keeps no switch. Either
knockout counts the rule's evaluations — a guard asked, an effect reached — so a proof whose
rule-off run fails with the rule never reached reads MISWIRED, a guard's or an effect's alike.

Each rule-off case also records its verdict in `TestResults/rule-proofs.json` in its test
project's output folder, rewritten whole as each case finishes: one row per rule id with the
worst verdict its proving tests reached — BROKEN, then VACUOUS, then MISWIRED, then
INCONCLUSIVE, the order devbook's `proof` procedure takes — and each test's name, verdict and
duration. A rule-off case's duration covers both its runs, and the cases run one at a time, so `ruleOffSeconds` is
what the proofs add to a test run.

### Reporting the proofs to devbook

[proof-recipe.md](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/proof-recipe.md), also in the package root, is a
recipe for devbook's `proof` procedure, whose own seed runs nothing: it reads `rule-proofs.json`
and returns one evidence item per invariant. Adopt `proof` through `devbook:update`, then replace
`.agents/skills/proof.md` with the recipe, front matter included.

## Proving a rule surfaced on a form

A rule a form shows through [`JSdotNet.Validation`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation/README.md) is proved a second time at that boundary: a
`[ProofFact]` that runs `EditContext.ValidateAsync` over the services `AddValidation()` registers
fails with the rule off only when the form really asked it.

Name the adapter the proof drives, and list the assemblies that hold the forms on the gate:

```csharp
[ProofFact("sample.booking.stay-is-a-night-or-more", Adapter = typeof(StayIsANightOrMoreOnForm))]
public async Task A_stay_of_no_nights_is_refused_on_the_form() { /* validate the form, assert the message */ }

public sealed class BookingRulesAreProved()
    : RuleCoverageGate(typeof(BookingRules).Assembly, typeof(BookingForm).Assembly);
```

- The knockout disables the guard, so the proof is PROVEN while the adapter asks it. An adapter
  that judges the value itself still refuses with the guard off: the proof turns VACUOUS and names
  the adapter that never asked.
- The rule-off case reports MISWIRED when `Adapter` is no `RuleAdapter`, or asks another rule than
  the proof names.
- The proof covers its rule for the gate as a proof at the aggregate does. The gate also fails
  while a `RuleAdapter` in its adapter assemblies has no proof naming it. The kit finds adapters by
  their base type's name, so `JSdotNet.Domain.Testing` takes no dependency on the validation package.
