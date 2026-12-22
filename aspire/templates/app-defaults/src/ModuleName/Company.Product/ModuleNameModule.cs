using JSdotNet.Handlers;
using Company.Product.Items;
using Company.Product.Items.Commands;
using Company.Product.Items.Queries;
using Company.Product.Items.Storage;
using Company.Product.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Company.Product;

public static class ModuleNameModule
{
    /// <summary>
    /// Registers the ModuleName module: its handlers inside the pipeline (ADR 0007), its ports and its
    /// unit of work. The host registers the DbContext itself.
    /// </summary>
    public static IServiceCollection AddModuleNameModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddValidation() // generated per assembly, so the module that holds the commands calls it
            .AddScoped<IItemRepository, ItemRepository>()
            .AddScoped<IItemReads, ItemReads>()
            .AddScoped<IModuleNameUnitOfWork, ModuleNameUnitOfWork>()
            .AddHandlers(handlers => handlers
                .AddScoped<ICommandHandler<CreateItem.Command, CreateItem.Response>, CreateItem.Handler>()
                .AddScoped<ICommandHandler<RenameItem.Command, RenameItem.Response>, RenameItem.Handler>()
                .AddScoped<IQueryHandler<GetItemById.Query, GetItemById.Response>, GetItemById.Handler>());
    }
}
