---
title: "Building Block: Validation"
date: 2026-12-20
status: Accepted
tags: [building-blocks, validation, jsdotnet-validation, rules, blazor-forms, commands]
---
# Building Block: Validation

`JSdotNet.Validation` and `JSdotNet.Validation.Blazor`: they put a [domain rule](domain-rules.md) on a
command or a form, so the caller gets the aggregate's own error before anything loads, without a second
copy of the rule. Part of the [building-block view](../05-building-block-view.md); the sources are
[src/JSdotNet.Validation](../../../src/JSdotNet.Validation/README.md) and
[src/JSdotNet.Validation.Blazor](../../../src/JSdotNet.Validation.Blazor/README.md).

## Interfaces

| Type | Does |
|---|---|
| `[Rule<TAdapter>]` | Checks a domain rule on a member of a command or form |
| `RuleAdapter<TModel, TValue>` | Maps the command or form onto the value the `Guard` judges |
| `CommandValidator.ValidateAsync` | Validates a command and answers a `Result`, one error per refused member |
| `messages.Add(editContext, error)` | Puts an error the save returned on its field, in Blazor |

## Integration

- The [handler pipeline](handler-pipeline.md#validation) calls `CommandValidator` for every command and
  query.
- A Blazor form validates with the same attributes
  ([08 Blazor forms](../08-crosscutting-concepts.md#blazor-forms)).
- Each assembly with a `[ValidatableType]` calls `AddValidation()` itself. A type without metadata is
  skipped without a warning.
- The aggregate enforces its rule again, because a check on the command never replaces it.

## Dependencies

| Direction | What | Through |
|---|---|---|
| Uses it | Commands and queries ([ADR 0006](../adr/0006-application-layer.md)) | `[Rule<T>]` |
| Uses it | Forms in `App.Components` ([ADR 0009](../adr/0009-frontend.md)) | `[Rule<T>]` and the Blazor package |
| It needs | [Domain Rules](domain-rules.md) | The `Guard` it asks |
| It needs | `Microsoft.Extensions.Validation` | The validation run and its generated metadata |
