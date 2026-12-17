# JSdotNet.Validation

Surfaces the named rules of [`JSdotNet.Domain`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain/README.md) on forms and commands.

```powershell
dotnet add package JSdotNet.Validation
```

## Surfacing a rule on a form

`JSdotNet.Validation` puts a guard on a form or command through `Microsoft.Extensions.Validation`,
so the form shows the aggregate's own rule before the save, with no second copy of its logic:

```csharp
[ValidatableType]
public sealed class BookingForm
{
    [Rule<StayIsANightOrMoreOnForm>]   // maps the form onto the guard and asks it
    public int? Nights { get; set; }
}

public sealed class StayIsANightOrMoreOnForm : RuleAdapter<BookingForm, int>
{
    protected override Guard<int> Guard => BookingRules.StayIsANightOrMore;

    protected override bool TryMap(BookingForm form, out int nights)
    {
        nights = form.Nights.GetValueOrDefault();
        return form.Nights is not null;   // nothing to judge yet
    }
}
```

- `RuleValidationAttribute` and `AsyncRuleValidationAttribute` (on `AsyncValidationAttribute`, for
  a policy that needs I/O) carry the rule id and fail with the rule's `Error`, as a
  `ValidationResult` on the member. An async rule answers only asynchronous validation: its
  synchronous `IsValid` throws, so a form that carries one is validated with
  `EditContext.ValidateAsync`, never `Validate`. `ErrorMessage` is the rule id, the key an `IStringLocalizer`
  looks a translation up by; with none, the message is the rule's own.
- `error.ToValidationResult(memberName)` and `result.ToValidationProblem(memberName)` turn an
  `Error` the aggregate returned into the same shapes, so a caller sees one format whichever layer
  caught it. `validationResult.ToError()` is the reverse: a rule's result gives its `Error` back,
  any other becomes `Error.Validation(<member>, <message>)`.
- `CommandValidator.ValidateAsync(command, services, cancellationToken)` validates a
  `[ValidatableType]` command for a handler pipeline and answers a `Result`: `Ok`, or a `Failure`
  with one `Error` per failing member — a rule's keeps the rule id as its code, any other is
  `Error.Validation` keyed by the member's path (`Stay.Guest`, `Stays[1].Guest` below the top
  level). With an `IStringLocalizerFactory` registered, a rule's error carries the translation of
  its rule id, or its own message when there is none. A type with no metadata is `Ok`; services
  without `AddValidation()` throw.

Validation is opt-in, and a form the source generator built no metadata for is skipped without a
word. Prove each surfaced rule at the form as well as at the aggregate, with
[`JSdotNet.Domain.Testing`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Domain.Testing/README.md).

[`JSdotNet.Validation.Blazor`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation.Blazor/README.md) puts an `Error` the save returned on its field.
