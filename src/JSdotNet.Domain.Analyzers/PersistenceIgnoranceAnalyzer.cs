using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace JSdotNet.Domain.Analyzers;

/// <summary>
/// JSDOM009: an <c>ImmutableAggregateRoot&lt;TSelf, TId&gt;</c> subtype, and every record declared
/// inside one, carries no persistence attribute — on the type, a property or a field, a backing
/// field's <c>[field: …]</c> and a positional parameter's <c>[property: …]</c> included. A
/// persistence attribute is one whose class, or a base of it, lives in
/// <c>System.ComponentModel.DataAnnotations.Schema</c> (<c>[Table]</c>, <c>[Column]</c>,
/// <c>[NotMapped]</c>, …) or in a <c>Microsoft.EntityFrameworkCore</c> namespace (<c>[Owned]</c>,
/// <c>[Index]</c>, <c>[PrimaryKey]</c>, …), or is one of the storage-only annotations
/// <c>[Key]</c>, <c>[Timestamp]</c> and <c>[ConcurrencyCheck]</c>. Validation annotations such as
/// <c>[Required]</c> or <c>[MaxLength]</c> are not. Mutable <c>AggregateRoot&lt;TId&gt;</c> and
/// <c>Entity&lt;TId&gt;</c> subtypes, a class nested in the aggregate and a field-like event's
/// <c>[field: …]</c> are not reported.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersistenceIgnoranceAnalyzer : DiagnosticAnalyzer
{
    private const string SchemaNamespace = "System.ComponentModel.DataAnnotations.Schema";
    private const string AnnotationsNamespace = "System.ComponentModel.DataAnnotations";
    private const string EntityFrameworkNamespace = "Microsoft.EntityFrameworkCore";

    private static readonly ImmutableHashSet<string> StorageOnlyAnnotations =
        ImmutableHashSet.Create(StringComparer.Ordinal, "KeyAttribute", "TimestampAttribute", "ConcurrencyCheckAttribute");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.PersistenceAttribute];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (DomainSymbols.From(start.Compilation) is not { ImmutableAggregateRoot: not null } domain)
            {
                return;
            }

            start.RegisterSymbolAction(type => AnalyzeType(type, domain), SymbolKind.NamedType);
            start.RegisterSymbolAction(member => AnalyzeMember(member, domain), SymbolKind.Property, SymbolKind.Field);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, DomainSymbols domain)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!domain.IsHeldImmutable(type))
        {
            return;
        }

        Report(context, type, type);

        // An auto-property's backing field is implicitly declared and gets no symbol action of its
        // own, but carries what [field: …] put on the property.
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { AssociatedSymbol: IPropertySymbol property } backingField)
            {
                Report(context, backingField, property);
            }
        }
    }

    private static void AnalyzeMember(SymbolAnalysisContext context, DomainSymbols domain)
    {
        var member = context.Symbol;
        if (member.IsImplicitlyDeclared || !domain.IsHeldImmutable(member.ContainingType))
        {
            return;
        }

        Report(context, member, member);
    }

    private static void Report(SymbolAnalysisContext context, ISymbol carrier, ISymbol named)
    {
        foreach (var attribute in carrier.GetAttributes())
        {
            if (attribute.AttributeClass is not { } attributeClass
                || !IsPersistenceAttribute(attributeClass)
                || attribute.ApplicationSyntaxReference is not { } syntax)
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.PersistenceAttribute,
                Location.Create(syntax.SyntaxTree, syntax.Span),
                named is INamedTypeSymbol ? named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) : named.Name,
                TrimSuffix(attributeClass.Name)));
        }
    }

    private static bool IsPersistenceAttribute(INamedTypeSymbol attributeClass)
    {
        for (var current = attributeClass; current is not null; current = current.BaseType)
        {
            var ns = current.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (ns == SchemaNamespace
                || ns == EntityFrameworkNamespace
                || ns.StartsWith(EntityFrameworkNamespace + ".", StringComparison.Ordinal)
                || (ns == AnnotationsNamespace && StorageOnlyAnnotations.Contains(current.Name)))
            {
                return true;
            }
        }

        return false;
    }

    private static string TrimSuffix(string name) =>
        name.EndsWith("Attribute", StringComparison.Ordinal) && name.Length > "Attribute".Length
            ? name.Substring(0, name.Length - "Attribute".Length)
            : name;
}
