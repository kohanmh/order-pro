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
    [InlineData("INSERT INTO customers.A VALUES (1);")]
    [InlineData("DELETE FROM customers.A;")]
    [InlineData("MERGE customers.A AS target USING (SELECT 1 AS Id) AS source ON target.Id = source.Id WHEN MATCHED THEN DELETE;")]
    [InlineData("CREATE TABLE customers.Copy (Id int);")]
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
    [InlineData("SELECT CAST(IsActive AS bit), CONVERT(nvarchar(36), Id) FROM customers.Stores;", true)]
    [InlineData("SELECT CONVERT(nvarchar(36), Id) FROM catalog.Products;", false)]
    [InlineData("SELECT CAST(Id AS catalog.StoreId) FROM customers.Stores;", false)]
    [InlineData("SELECT IsActive FROM [customers].[Stores] WITH (HOLDLOCK, ROWLOCK) WHERE Id = @storeId AND CustomerId = @customerId;", true)]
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
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Assert.Equal(2, diagnostics.Count(d => d.Id == "OPP001"));
        foreach (string id in new[] { "OPP002", "OPP003", "OPP004", "OPP005", "OPP006", "OPP007", "OPP008" })
        {
            Assert.Contains(diagnostics, d => d.Id == id && d.Severity == DiagnosticSeverity.Error);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pilot_rules_require_explicit_policies_and_owning_contracts(bool optIn)
    {
        const string source = """
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
            using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
            using OrderPro.Modules.Catalog.Infrastructure;
            namespace OrderPro.Modules.Customers.Infrastructure
            {
                public sealed class Marker {}
                public sealed class Example
                {
                    public void Good(IDapperQueryExecutor<Marker> executor, IBusinessIdempotencyStore<Marker> store)
                    {
                        executor.Query(QueryConsistency.Strong);
                        executor.Query(QueryConsistency.Eventual);
                    }

                    public Foreign Find() => new Foreign();
                    public void Bad(IDapperQueryExecutor<Marker> executor, IBusinessIdempotencyStore<string> store)
                    {
                        executor.Query(default);
                        executor.Query((QueryConsistency)42);
                        ModuleInboxRegistration.MapModuleConsumerOutbox();
                    }
                }
            }
            namespace OrderPro.BuildingBlocks.Application.Data
            {
                public enum QueryConsistency { Eventual = 1, Strong = 2 }
            }
            namespace OrderPro.BuildingBlocks.Application.Idempotency
            {
                public interface IBusinessIdempotencyStore<TModule> {}
            }
            namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries
            {
                public interface IDapperQueryExecutor<TModule> { void Query(QueryConsistency policy); }
            }
            namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox
            {
                public static class ModuleInboxRegistration { public static void MapModuleConsumerOutbox() {} }
            }
            """;
        CSharpCompilation foreign = Compile("OrderPro.Modules.AnalyzerFixture.Infrastructure",
            "namespace OrderPro.Modules.Catalog.Infrastructure { public sealed class Foreign {} }", []);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, optIn, foreign.ToMetadataReference());
        if (!optIn)
        {
            Assert.DoesNotContain(diagnostics, diagnostic =>
                diagnostic.Id is "OPP009" or "OPP010" or "OPP011" or "OPP012");
            return;
        }

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == "OPP009"));
        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "OPP010");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP011");
        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "OPP012");
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source, bool optIn = false, params MetadataReference[] references)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        CSharpCompilation compilation = Compile("OrderPro.Modules.Customers.Application", source, references);
        Assert.DoesNotContain(compilation.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var options = new AnalyzerOptions([], new PilotConfig(optIn));
        return await compilation.WithAnalyzers([new PersistenceAnalyzer()], options).GetAnalyzerDiagnosticsAsync(ct);
    }

    private static CSharpCompilation Compile(string assembly, string source, MetadataReference[] references)
    {
        string runtime = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> assemblies = runtime.Split(Path.PathSeparator)
            .Append(typeof(DbContext).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        return CSharpCompilation.Create(assembly,
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            assemblies.Concat(references), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private sealed class PilotConfig(bool optIn) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new ModuleOptions(optIn);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class ModuleOptions(bool optIn) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            bool found = optIn && key == "orderpro_persistence_module";
            value = found ? "OrderPro.Modules.Customers" : "";
            return found;
        }
    }
}
