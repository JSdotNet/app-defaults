using Microsoft.CodeAnalysis;

namespace JSdotNet.Domain.Analyzers.UnitTests;

/// <summary>
/// JSDOM009: an immutable aggregate, its members and the records nested in it carry no persistence
/// attribute; its mapping lives in <c>Storage/</c>.
/// </summary>
public class PersistenceIgnoranceAnalyzerTests
{
    // EF Core is not referenced by the harness; this stands in for its attributes by namespace.
    private const string EntityFramework = """
        namespace Microsoft.EntityFrameworkCore
        {
            [System.AttributeUsage(System.AttributeTargets.Class)]
            public sealed class OwnedAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Class)]
            public sealed class PrimaryKeyAttribute(string property) : System.Attribute
            {
                public string Property { get; } = property;
            }
        }
        """;

    private const string Booking = """
        using System.ComponentModel.DataAnnotations;
        using System.ComponentModel.DataAnnotations.Schema;
        using JSdotNet.Domain.Entities;
        using Microsoft.EntityFrameworkCore;

        {0}
        public sealed record Booking : ImmutableAggregateRoot<Booking, int>
        {
            public override int Id { get; }

            {1}

            public bool Equals(Booking? other) => base.Equals(other);
            public override int GetHashCode() => base.GetHashCode();
        }
        """;

    private static string Subject(string onType, string members) =>
        Booking.Replace("{0}", onType, StringComparison.Ordinal).Replace("{1}", members, StringComparison.Ordinal);

    [Theory]
    [InlineData("[Table(\"bookings\")]", "Table")]
    [InlineData("[Owned]", "Owned")]
    [InlineData("[PrimaryKey(nameof(Id))]", "PrimaryKey")]
    public async Task Should_ReportAnError_When_AnImmutableAggregateCarriesAPersistenceAttribute(string attribute, string name)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), Subject(attribute, string.Empty), EntityFramework);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("JSDOM009", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(attribute.Trim('[', ']'), diagnostic.Spanned());
        Assert.Contains($"[{name}]", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[Column(\"nights\")] public int Nights { get; private init; }")]
    [InlineData("[NotMapped] public int Nights => 0;")]
    [InlineData("[Key] public int Number { get; private init; }")]
    [InlineData("[Timestamp] public byte[]? Stamp => null;")]
    [InlineData("[ConcurrencyCheck] public int Nights { get; private init; }")]
    [InlineData("[DatabaseGenerated(DatabaseGeneratedOption.None)] private readonly int _nights;")]
    [InlineData("[field: Column(\"nights\")] public int Nights { get; private init; }")]
    public async Task Should_ReportAnError_When_AMemberCarriesAPersistenceAttribute(string members)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), Subject(string.Empty, members), EntityFramework);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("JSDOM009", diagnostic.Id);
        Assert.Contains(diagnostic.Spanned() + "]", members, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_ReportAnError_When_APositionalPropertyCarriesAPersistenceAttribute()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), """
            using System.ComponentModel.DataAnnotations.Schema;
            using JSdotNet.Domain.Entities;

            public sealed record Stay(int Key, [property: Column("nights")] int Nights) : ImmutableAggregateRoot<Stay, int>
            {
                public override int Id => Key;
                public bool Equals(Stay? other) => base.Equals(other);
                public override int GetHashCode() => base.GetHashCode();
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Contains("'Nights'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_ReportAnError_When_ARecordNestedInAnImmutableAggregateCarriesOne()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(
            new PersistenceIgnoranceAnalyzer(),
            Subject(string.Empty, "[Owned] public sealed record Line([property: Column(\"qty\")] int Quantity);"),
            EntityFramework);

        Assert.Equal(["Owned", "Column(\"qty\")"], diagnostics.Select(diagnostic => diagnostic.Spanned()));
    }

    [Fact]
    public async Task Should_ReportAnError_When_TheAttributeDerivesFromAPersistenceAttribute()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), """
            using System.ComponentModel.DataAnnotations.Schema;
            using JSdotNet.Domain.Entities;

            public sealed class BookingsAttribute() : TableAttribute("bookings");

            [Bookings]
            public sealed record Booking : ImmutableAggregateRoot<Booking, int>
            {
                public override int Id { get; }
            }
            """);

        Assert.Equal("JSDOM009", Assert.Single(diagnostics).Id);
    }

    [Theory]
    [InlineData("[Required] public string Name { get; private init; } = \"\";")]
    [InlineData("[MaxLength(40)] public string Name { get; private init; } = \"\";")]
    [InlineData("[System.Obsolete] public int Nights { get; private init; }")]
    public async Task Should_NotReport_When_AnAttributeIsNotAboutPersistence(string members)
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), Subject(string.Empty, members), EntityFramework);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Should_NotReport_When_AMutableAggregateOrAPlainTypeCarriesOne()
    {
        var diagnostics = await AnalyzerHarness.AnalyzeAsync(new PersistenceIgnoranceAnalyzer(), """
            using System.ComponentModel.DataAnnotations;
            using System.ComponentModel.DataAnnotations.Schema;
            using JSdotNet.Domain.Entities;

            [Table("orders")]
            public sealed class Order(int id) : AggregateRoot<int>(id)
            {
                [Column("total")] public decimal Total { get; private set; }
            }

            [Table("order_rows")]
            public sealed class OrderRow
            {
                [Key] public int Id { get; set; }
            }
            """);

        Assert.Empty(diagnostics);
    }
}
