using Company.Product;
using Company.Product.Api;
using Company.Product.Items.Storage;
using Microsoft.AspNetCore.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddSqlServerDbContext<ModuleNameDbContext>("modulecontext-db");
builder.Services.AddModuleNameModule();
builder.Services.AddProblemDetails();

// Every use case nests a Command or Query and a Response, so a schema is named after both (ADR 0009).
builder.Services.AddOpenApi(options => options.CreateSchemaReferenceId = type =>
    type.Type.DeclaringType is { } useCase
        ? useCase.Name + type.Type.Name
        : OpenApiOptions.CreateDefaultSchemaReferenceId(type));

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.MapModuleNameRoutes();
app.MapOpenApi();

app.Run();
