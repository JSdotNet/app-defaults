# JSdotNet.Aspire.Hosting

The Aspire 17 hosting integration that holds the JSdotNet hosting choices, so every app that uses a
resource sets it up the same way. The Aspire config source in this repository lists it under
`integrationSources`, so `aspire add` finds it once the source is accepted.

```csharp
var db = builder.AddSqlServerDatabase("sql", "orders-db");
var monitoring = builder.AddMonitoring("insights");

builder.AddDotnetProject("orders-api", "../../Orders/Contoso.Orders.Api/Contoso.Orders.Api.csproj")
    .WithReference(db).WaitFor(db)
    .WithHealthCheck()                           // healthy once /health answers
    .WithMonitoring(monitoring);                 // Application Insights when deployed
```

| Method | Deployed | Under `aspire run` |
|---|---|---|
| `AddSqlServerDatabase` / `AddPostgresDatabase` | Azure SQL / Azure Database for PostgreSQL flexible server | A container with a data volume and `ContainerLifetime.Persistent`, or with `LocalDatabase: Instance` the connection string `ConnectionStrings:{database}` |
| `AddMonitoring` | A Log Analytics workspace with retention and daily cap, Application Insights on it, and the default alert rules | Nothing: the dashboard shows the telemetry |
| `WithMonitoring` | References Application Insights | Nothing |
| `WithHealthCheck` | HTTP health check on `/health`, the endpoint ServiceDefaults maps | The same |
| `AddAlerts`, `WithAlertLimit`, `WithHealthChecks` | The six alert rules, an action group and a Logic App relay to GitHub (`repository_dispatch` of type `azure-alert`), used by `AddMonitoring` | Not added |

## Options

Read from the AppHost's `AppDefaults` configuration section; every method also takes an
`Action<AppDefaultsHostingOptions>` to override it in code.

```json
{
  "AppDefaults": {
    "LocalDatabase": "Container",
    "Monitoring": {
      "ProvisionWhenRunning": false,
      "RetentionDays": 30,
      "DailyCapGb": 1,
      "FailedRequestPercent": 5,
      "ExceptionCount": 10,
      "P95LatencyMs": 1000,
      "HealthUrls": []
    }
  }
}
```

Set the limits per environment in `appsettings.{Environment}.json`, and `LocalDatabase: Instance` with
its connection string in a developer's user secrets. The alerts add two parameters every deployed
environment sets: `{name}-alerts-github-repository` and the secret `{name}-alerts-github-token`.
