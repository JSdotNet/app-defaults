using System.Reflection;
using System.Text.RegularExpressions;
using Company.Product.Contracts.Items;
using Company.Product.Storage;
using JSdotNet.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;
using NetArchTest.Rules;
using Xunit;

namespace Company.Product.ArchitectureTests;

/// <summary>
/// The dependency rules of a module (ADR 0004, ADR 0005), checked by namespace because it follows the
/// folder, and the pipeline around its handlers (ADR 0007).
/// </summary>
public sealed class ModuleBoundaryTests
{
    private const string EntityFrameworkCore = "Microsoft.EntityFrameworkCore";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string Mcp = "ModelContextProtocol";

    private static readonly Assembly _module = typeof(AssemblyReference).Assembly;
    private static readonly string _domain = Folder("Domain");
    private static readonly string _storage = Folder("Storage");

    /// <summary>The classes that handle a command or a query, each nested in its use case.</summary>
    private static readonly Type[] _handlers = [.. _module.GetTypes().Where(type => HandlerKind(type) is not null)];

    [Fact]
    public void Domain_UsesNoTechnology() =>
        AssertNoDependency(InFolder(_domain), EntityFrameworkCore, AspNetCore, Mcp);

    [Fact]
    public void Domain_UsesNoStorageAndNoUseCase() =>
        AssertNoDependency(InFolder(_domain), [.. StorageNamespaces(), .. _handlers.Select(handler => handler.DeclaringType!.FullName!)]);

    [Fact]
    public void OnlyStorage_UsesEntityFrameworkCore() =>
        AssertNoDependency(Types.InAssembly(_module).That().DoNotResideInNamespaceMatching(_storage), EntityFrameworkCore);

    [Fact]
    public void OnlyTheUnitOfWork_BeginsATransaction() =>
        AssertNoDependency(
            InFolder(_storage).And().DoNotImplementInterface(typeof(IUnitOfWork)), $"{EntityFrameworkCore}.Storage.IDbContextTransaction");

    [Fact]
    public void QueryHandlers_TakeNoRepositoryAndNoDbContext() =>
        Assert.DoesNotContain(
            _handlers.Where(handler => HandlerKind(handler) == typeof(IQueryHandler<,>))
                .SelectMany(handler => handler.GetConstructors().SelectMany(constructor => constructor.GetParameters())),
            parameter => parameter.ParameterType.Name.EndsWith("Repository", StringComparison.Ordinal)
                || parameter.ParameterType.IsAssignableTo(typeof(IUnitOfWork))
                || parameter.ParameterType.IsAssignableTo(typeof(DbContext)));

    /// <summary>A use case sits in its kind's folder: <c>Commands/</c> or <c>Queries/</c> (ADR 0004).</summary>
    [Fact]
    public void UseCases_SitInTheirKindsFolder() =>
        Assert.All(_handlers, handler => Assert.EndsWith(
            HandlerKind(handler) == typeof(ICommandHandler<,>) ? ".Commands" : ".Queries",
            handler.Namespace,
            StringComparison.Ordinal));

    [Fact]
    public void Queries_UseNoRepositoryAndNoUnitOfWork() =>
        AssertNoDependency(
            InFolder(Folder("Queries")),
            [typeof(IUnitOfWork).FullName!, .. _module.GetTypes().Where(IsWritePort).Select(type => type.FullName!)]);

    [Fact]
    public void Contracts_ReferenceNoOtherProject() => AssertReferencesNoProject(typeof(IRenameItemSpec).Assembly);

    [Fact]
    public void Core_ReferencesNoOtherProjectAndNoHostOrDatabase()
    {
        AssertReferencesNoProject(typeof(Core.AssemblyReference).Assembly);
        AssertNoDependency(
            Types.InAssembly(typeof(Core.AssemblyReference).Assembly).That().AreClasses(), EntityFrameworkCore, AspNetCore);
    }

    /// <summary>Validation skips a type without the attribute and reports nothing.</summary>
    [Fact]
    public void CommandsAndQueries_AreValidatable() =>
        Assert.All(_handlers, handler => Assert.True(
            HandlerInterface(handler)!.GenericTypeArguments[0].IsDefined(typeof(ValidatableTypeAttribute)),
            $"{handler.FullName}: its command or query has no [ValidatableType]."));

    [Fact]
    public void Handlers_ResolveInsideThePipelineInOrder()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddDbContext<ModuleNameDbContext>(options => options.UseSqlServer("Server=never-opened"))
            .AddModuleNameModule();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var pipelines = services
            .Where(service => IsHandlerKind(service.ServiceType))
            .Select(service => Unwrap(scope.ServiceProvider.GetRequiredService(service.ServiceType)))
            .ToList();

        Assert.NotEmpty(_handlers);
        Assert.Equal(_handlers.ToHashSet(), pipelines.Select(pipeline => pipeline[^1]).ToHashSet());
        Assert.All(pipelines, pipeline => Assert.Equal(
            ["TracingDecorator`2", "ValidationDecorator`2", "ErrorsDecorator`2"], // internal to JSdotNet.Handlers
            pipeline[..^1].Select(decorator => decorator.GetGenericTypeDefinition().Name)));
    }

    /// <summary>The types around a handler from outer to inner, the handler itself last.</summary>
    private static List<Type> Unwrap(object handler)
    {
        var pipeline = new List<Type>();
        for (var current = handler; current is not null; current = Inner(current))
        {
            pipeline.Add(current.GetType());
        }

        return pipeline;

        static object? Inner(object outer) => outer.GetType()
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Select(field => field.GetValue(outer))
            .FirstOrDefault(value => value is not null && HandlerInterface(value.GetType()) is not null);
    }

    private static bool IsWritePort(Type type) =>
        (type.IsInterface && (type.Name.EndsWith("Repository", StringComparison.Ordinal) || type.IsAssignableTo(typeof(IUnitOfWork))))
        || type.IsAssignableTo(typeof(DbContext));

    private static Type? HandlerKind(Type type) => HandlerInterface(type)?.GetGenericTypeDefinition();

    private static Type? HandlerInterface(Type type) => Array.Find(type.GetInterfaces(), IsHandlerKind);

    private static bool IsHandlerKind(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>));

    /// <summary>The namespace of a folder of the module, at its root or inside an area.</summary>
    private static string Folder(string name) => $@"^{Regex.Escape(typeof(AssemblyReference).Namespace!)}\.(.+\.)?{name}(\.|$)";

    private static PredicateList InFolder(string folder) => Types.InAssembly(_module).That().ResideInNamespaceMatching(folder);

    private static IEnumerable<string> StorageNamespaces() => _module.GetTypes()
        .Select(type => type.Namespace)
        .OfType<string>()
        .Where(name => Regex.IsMatch(name, _storage))
        .Distinct();

    private static void AssertReferencesNoProject(Assembly assembly) =>
        Assert.DoesNotContain(
            assembly.GetReferencedAssemblies(),
            reference => reference.Name!.StartsWith(typeof(AssemblyReference).Namespace!, StringComparison.Ordinal));

    private static void AssertNoDependency(PredicateList types, params string[] forbidden)
    {
        Assert.NotEmpty(types.GetTypes()); // a rule over an empty folder proves nothing

        var result = types.ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}
