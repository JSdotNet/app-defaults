# JSdotNet.Validation.Blazor

Shows the `Error` a save returned on the Blazor form field its rule belongs to, for an error that
the form's own validation let through.

```powershell
dotnet add package JSdotNet.Validation.Blazor
```

```csharp
var messages = new ValidationMessageStore(editContext);

switch (booking.Extend(form.Nights.GetValueOrDefault()))
{
    case Ok<Booking> ok:
        booking = ok.Value;   // the new version; the one before is unchanged
        break;
    case Failure failure:
        messages.Add(editContext, failure.Error);
        break;
}
```

The message goes on the field whose `[Rule]` carries the error's code, or on the form as a whole
when none does. `[Rule]` and the adapters behind it come from [`JSdotNet.Validation`](https://github.com/JSdotNet/app-defaults/blob/main/src/JSdotNet.Validation/README.md).
