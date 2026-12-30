using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.RegularExpressions;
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

    [Fact]
    public async Task Pilot_rejects_all_save_overloads_and_the_EF_state_manager_interface()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore;
            using Microsoft.EntityFrameworkCore.Internal;
            using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
            namespace OrderPro.Modules.Customers.Infrastructure
            {
                public sealed class Probe
                {
                    public void Save(object value)
                    {
                        var context = (DbContext)value;
                        context.SaveChanges();
                        context.SaveChanges(false);
                        _ = context.SaveChangesAsync();
                        _ = context.SaveChangesAsync(false);
                        IStateManager manager = ((IDbContextDependencies)value).StateManager;
                        manager.SaveChanges(false);
                        _ = manager.SaveChangesAsync(false);
                    }
                }
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, optIn: true);
        Assert.Equal(6, diagnostics.Count(diagnostic => diagnostic.Id == "OPP001"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP002"
            && diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(diagnostic.Location.SourceSpan).Contains("IDbContextDependencies", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pilot_accepts_explicit_query_policies_and_owning_unit_of_work()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
            namespace OrderPro.Modules.Customers.Infrastructure
            {
                public sealed class Marker {}
                public interface ICustomersUnitOfWork { Task SaveChangesAsync(CancellationToken token); }
                public sealed class Probe
                {
                    public async Task Store(ICustomersUnitOfWork unitOfWork, IBusinessIdempotencyStore<Marker> store,
                        IDapperQueryExecutor<Marker> executor, CancellationToken token)
                    {
                        executor.Query(QueryConsistency.Strong);
                        executor.Query(QueryConsistency.Eventual);
                        await unitOfWork.SaveChangesAsync(token);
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
            """;
        Assert.Empty(await AnalyzeAsync(source, optIn: true));
    }

    [Fact]
    public void Customers_does_not_suppress_persistence_diagnostics()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "Customers", "src");
        string[] policyIds = [.. new PersistenceAnalyzer().SupportedDiagnostics.Select(rule => rule.Id)];
        foreach (string file in Directory.EnumerateFiles(module, "*", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(fragment => fragment is "bin" or "obj")))
        {
            string extension = Path.GetExtension(file);
            if (extension == ".cs")
            {
                string text = File.ReadAllText(file);
                if (text.Contains("#pragma", StringComparison.Ordinal) || text.Contains("SuppressMessage", StringComparison.Ordinal))
                {
                    Assert.True(!SuppressesPersistence(text, policyIds), file);
                }
            }
            else if (extension is ".csproj" or ".props" or ".targets" or ".globalconfig" || Path.GetFileName(file) == ".editorconfig")
            {
                CheckSettings(file, policyIds);
            }
        }

        for (DirectoryInfo? ancestor = Directory.GetParent(module); ancestor is not null; ancestor = ancestor.Parent)
        {
            foreach (string name in new[] { ".editorconfig", ".globalconfig", "Directory.Build.props", "Directory.Build.targets" })
            {
                string file = Path.Combine(ancestor.FullName, name);
                if (File.Exists(file))
                {
                    CheckSettings(file, policyIds);
                }
            }

            if (ancestor.FullName == root.FullName)
            {
                break;
            }
        }
    }

    [Fact]
    public void Suppression_guard_rejects_all_warning_pragmas_and_persistence_attributes()
    {
        string[] ids = ["OPP001"];
        Assert.True(SuppressesPersistence("#pragma warning disable", ids));
        Assert.True(SuppressesPersistence("#pragma warning disable OPP001", ids));
        Assert.True(SuppressesPersistence(
            """[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("Persistence", "OPP001:Direct EF save")]""", ids));
        Assert.False(SuppressesPersistence("#pragma warning disable 612, 618", ids));
        Assert.False(SuppressesPersistence("// #pragma warning disable OPP001", ids));
    }

    [Fact]
    public async Task Opt_in_executor_boundary_blocks_raw_store_and_request_construction_only_in_application()
    {
        const string source = """
            using OrderPro.BuildingBlocks.Application.Idempotency;
            namespace OrderPro.Modules.Customers.Application
            {
                public sealed class Marker {}
                public sealed class Probe
                {
                    public void Bad(IBusinessIdempotencyStore<Marker> raw, BusinessIdempotencyRequest prior) { raw.Complete(); _ = new BusinessIdempotencyRequest(); _ = prior with { }; _ = System.Security.Cryptography.SHA256.HashData(new byte[] { 1 }); }
                    public void Good(IBusinessIdempotency<Marker> executor) { executor.Execute(); }
                }
            }
            namespace OrderPro.Modules.Customers.Infrastructure
            {
                public sealed class Composition
                {
                    public void Register(IBusinessIdempotencyStore<OrderPro.Modules.Customers.Application.Marker> raw) {}
                }
            }
            namespace OrderPro.BuildingBlocks.Application.Idempotency
            {
                public interface IBusinessIdempotencyStore<TModule> { void Complete(); }
                public interface IBusinessIdempotency<TModule> { void Execute(); }
                public sealed record BusinessIdempotencyRequest;
            }
            """;
        CancellationToken ct = TestContext.Current.CancellationToken;
        CSharpCompilation compilation = Compile("OrderPro.Modules.Customers.Application", source, []);
        Assert.DoesNotContain(compilation.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var enabled = new AnalyzerOptions([], new PilotConfig(true, true));
        ImmutableArray<Diagnostic> errors = await compilation.WithAnalyzers([new PersistenceAnalyzer()], enabled).GetAnalyzerDiagnosticsAsync(ct);
        Diagnostic[] bypasses = [.. errors.Where(diagnostic => diagnostic.Id == "OPP013")];
        Assert.True(bypasses.Length >= 5);
        Assert.Contains(bypasses, d => d.Location.SourceTree!.GetText(ct).ToString(d.Location.SourceSpan).Contains("HashData", StringComparison.Ordinal));
        Assert.Contains(bypasses, d => d.Location.SourceTree!.GetText(ct).ToString(d.Location.SourceSpan).Contains("with", StringComparison.Ordinal));
        Assert.All(bypasses, diagnostic =>
        {
            string line = diagnostic.Location.SourceTree!.GetText(ct).Lines.GetLineFromPosition(diagnostic.Location.SourceSpan.Start).ToString();
            Assert.Contains("Bad", line, StringComparison.Ordinal);
        });
        var disabled = new AnalyzerOptions([], new PilotConfig(true));
        Assert.DoesNotContain(await compilation.WithAnalyzers([new PersistenceAnalyzer()], disabled).GetAnalyzerDiagnosticsAsync(ct), d => d.Id == "OPP013");
    }

    private static bool SuppressesPersistence(string source, string[] ids)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SyntaxNode root = CSharpSyntaxTree.ParseText(source, cancellationToken: ct).GetRoot(ct);
        return root.DescendantTrivia(descendIntoTrivia: true).Select(trivia => trivia.GetStructure())
            .OfType<PragmaWarningDirectiveTriviaSyntax>()
            .Any(pragma => pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
                && (pragma.ErrorCodes.Count == 0 || pragma.ErrorCodes.Any(code => ids.Contains(code.ToString(), StringComparer.OrdinalIgnoreCase))))
            || root.DescendantNodes().OfType<AttributeSyntax>().Any(attribute =>
                attribute.Name.ToString().Contains("SuppressMessage", StringComparison.Ordinal)
                && attribute.DescendantTokens().Any(token => ids.Any(id => token.ValueText.StartsWith(id, StringComparison.OrdinalIgnoreCase))));
    }

    private static void CheckSettings(string file, string[] policyIds)
    {
        string text = File.ReadAllText(file);
        Assert.DoesNotMatch(
            "(?i)<(?:RunAnalyzers|RunAnalyzersDuringBuild|EnableNETAnalyzers)>\\s*false\\s*<", text);
        foreach (string id in policyIds)
        {
            Assert.DoesNotMatch($"(?im)^\\s*dotnet_diagnostic\\.{id}\\.severity\\s*=\\s*(?!error\\b)\\w+", text);
            Assert.DoesNotMatch($"(?is)<(?:NoWarn|WarningsNotAsErrors)>[^<]*{id}", text);
        }

        Assert.DoesNotMatch(
            "(?im)^\\s*dotnet_analyzer_diagnostic(?:\\.category-Persistence)?\\.severity\\s*=\\s*(none|silent|suggestion|warning)\\b", text);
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

    private sealed class PilotConfig(bool optIn, bool executorOptIn = false) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new ModuleOptions(optIn, executorOptIn);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class ModuleOptions(bool optIn, bool executorOptIn) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            if (executorOptIn && key == "orderpro_persistence_idempotency_executor")
            {
                value = "true";
                return true;
            }
            bool found = optIn && key == "orderpro_persistence_module";
            value = found ? "OrderPro.Modules.Customers" : "";
            return found;
        }
    }
}
