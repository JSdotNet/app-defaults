using Company.Product;
using Company.Product.Api;
using Company.Product.Storage;
using Microsoft.AspNetCore.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddSqlServerDbContext<ModuleNameDbContext>("modulecontext-db");
builder.Services.AddModuleNameModule();
builder.Services.AddProblemDetails();
builder.Services.AddApiSecurity();

// Every use case nests a Command or Query and a Response, so a schema is named after both (ADR 0009).
builder.Services.AddOpenApi(options => options.CreateSchemaReferenceId = type =>
    type.Type.DeclaringType is { } useCase
        ? useCase.Name + type.Type.Name
        : OpenApiOptions.CreateDefaultSchemaReferenceId(type));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // a 401, 403 or 429 has no body of its own; this makes it Problem Details (ADR 0009)
app.UseApiSecurity();
app.MapDefaultEndpoints();
app.MapModuleNameRoutes();
app.MapOpenApi();

app.Run();
