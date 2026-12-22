using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Analyzers;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class PersistenceEnforcementTests
{
    [Fact]
    public async Task All_direct_save_overloads_are_blocked_through_the_EF_base_type()
    {
        DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
            .UseSqlServer("Server=(local);Database=unused;Integrated Security=true").Options;
        await using DbContext context = new CustomersDbContext(options);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges(false));
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await context.SaveChangesAsync(ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await context.SaveChangesAsync(false, ct));
    }

    [Theory]
    [InlineData("SELECT 1; SELECT 2;")]
    [InlineData(";WITH t AS (SELECT 1 AS x) SELECT x FROM t UNION ALL SELECT 2;")]
    [InlineData("SELECT 1 WHERE 1 IN /* list */ @Ids;")]
    [InlineData("SELECT 'DROP TABLE x;'; -- UPDATE")]
    [InlineData("SELECT a.Id, b.Id FROM customers.A a JOIN customers.B b ON a.Id=b.Id ORDER BY a.Id OFFSET 1 ROWS FETCH NEXT 2 ROWS ONLY;")]
    public void Validator_accepts_reviewed_query_shapes(string sql) => ReadOnlySqlValidator.Validate(sql);

    [Theory]
    [InlineData("SELECT 1; UPDATE customers.A SET Id=2;")]
    [InlineData("WITH a AS (SELECT 1 AS Id) DELETE FROM a;")]
    [InlineData("SELECT * INTO customers.Copy FROM customers.A;")]
    [InlineData("SELECT NEXT VALUE FOR customers.Seq;")]
    [InlineData("SELECT @a = 2;")]
    [InlineData("EXEC(N'SELECT 1')")]
    [InlineData("SET NOCOUNT ON; SELECT 1;")]
    [InlineData("SELECT 1; BEGIN TRANSACTION;")]
    [InlineData("SELECT * FROM OPENQUERY([linked], 'SELECT 1');")]
    [InlineData("SELECT 1;\nGO\nSELECT 2;")]
    public void Validator_rejects_entire_batch_if_any_part_is_not_read_only(string sql) =>
        Assert.Throws<InvalidOperationException>(() => ReadOnlySqlValidator.Validate(sql));

    [Theory]
    [InlineData("WITH recent AS (SELECT Id FROM [customers].Stores) SELECT r.Id FROM recent r; SELECT Id FROM customers.Cities;", true)]
    [InlineData("SELECT dbo.Lookup(Id) FROM customers.Stores;", false)]
    [InlineData("SELECT customers.Lookup(Id) FROM customers.Stores;", true)]
    [InlineData("SELECT Id FROM Stores;", false)]
    [InlineData("SELECT Id FROM customers.Stores WHERE EXISTS (SELECT 1 FROM catalog.Products);", false)]
    [InlineData("SELECT 1; SELECT * FROM catalog.Products;", false)]
    [InlineData("SELECT Id FROM archive.customers.Stores;", false)]
    [InlineData("WITH recent AS (SELECT Id FROM customers.Stores) SELECT Id FROM recent; SELECT Id FROM recent;", false)]
    public void Validator_enforces_schema_without_treating_aliases_and_ctes_as_tables(string sql, bool allowed)
    {
        Exception? error = Record.Exception(() => ReadOnlySqlValidator.Validate(sql, "customers"));
        if (allowed)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.IsType<InvalidOperationException>(error);
        }
    }

    [Fact]
    public async Task Analyzer_uses_resolved_types_for_casts_method_groups_and_provider_leaks()
    {
        const string source = """
            using System;
            using System.Data.Common;
            using System.Linq;
            using Microsoft.EntityFrameworkCore;
            using Microsoft.Extensions.Configuration;
            using Dapper;
            namespace Dapper { public static class SqlMapper { public static void Query(this DbConnection db, string sql) {} } }
            namespace OrderPro.Modules.Customers.Application {
                public sealed class Example {
                    public IQueryable<int> Leak() => throw new InvalidOperationException();
                    public void Bad(object value, DbConnection connection, IConfiguration config) {
                        var db = (DbContext)value;
                        db.SaveChanges();
                        Func<bool, int> saveAgain = db.SaveChanges;
                        connection.Query("SELECT 1");
                        connection.BeginTransaction();
                        _ = config["ConnectionStrings:WriteDatabase"];
                        _ = db.Database.ExecuteSqlRaw("SELECT 1");
                    }
                    public void SaveChanges() {}
                    public void Good() => SaveChanges();
                }
            }
            """;
        string runtime = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> assemblies = runtime.Split(Path.PathSeparator)
            .Append(typeof(DbContext).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("OrderPro.Modules.Customers.Application",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            assemblies, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compilation.GetDiagnostics(TestContext.Current.CancellationToken), d => d.Severity == DiagnosticSeverity.Error);
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new PersistenceAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, diagnostics.Count(d => d.Id == "OPP001"));
        foreach (string id in new[] { "OPP002", "OPP003", "OPP004", "OPP005", "OPP006", "OPP007", "OPP008" })
        {
            Assert.Contains(diagnostics, d => d.Id == id && d.Severity == DiagnosticSeverity.Error);
        }
    }
}
