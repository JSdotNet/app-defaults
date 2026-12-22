using Company.Product.Items.Commands;
using Company.Product.Items.Queries;

namespace Company.Product.Api;

internal static class ModuleNameRoutes
{
    /// <summary>
    /// The /modulename route group: tags, authorization and rate limits go here. The handler pipeline
    /// validates, so the group turns minimal-API validation off (ADR 0009).
    /// </summary>
    public static IEndpointRouteBuilder MapModuleNameRoutes(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/modulename")
            .WithTags("ModuleName")
            .DisableValidation()
            .MapCreateItem()
            .MapGetItemById()
            .MapRenameItem();

        return app;
    }
}
