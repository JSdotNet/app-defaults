var builder = DistributedApplication.CreateBuilder(args);

// JSdotNet.AppDefaults.Hosting (ADR 0004): a persistent data volume and the shared /health check.
var database = builder.AddDefaultsSqlServer("sql").AddDatabase("modulecontext-db");

var api = builder.AddDotnetProject("modulecontext-api", "../../ModuleName/Company.Product.Api/Company.Product.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithDefaultsHealthCheck();

// Deployed telemetry goes to Azure Monitor; locally the Aspire dashboard receives it (ADR 0012).
if (builder.ExecutionContext.IsPublishMode)
{
    api.WithReference(builder.AddAzureApplicationInsights("monitoring"));
}

builder.Build().Run();
