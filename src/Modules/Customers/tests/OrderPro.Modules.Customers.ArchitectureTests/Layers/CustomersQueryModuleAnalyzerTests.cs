using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using OrderPro.BuildingBlocks.Analyzers;
using OrderPro.Modules.Customers.Infrastructure;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public sealed class CustomersQueryModuleAnalyzerTests
{
    [Theory]
    [InlineData("IDapperQueryExecutor")]
    [InlineData("IReadTransactionExecutor")]
    public async Task Different_marker_in_the_owning_infrastructure_is_rejected(string executor)
    {
        string source = $$"""
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

            namespace OrderPro.Modules.Customers.Infrastructure;
            internal sealed class OtherQueryModule;
            internal sealed class Probe
            {
                public void Read({{executor}}<OtherQueryModule> executor) { }
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP003" && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("IDapperQueryExecutor")]
    [InlineData("IReadTransactionExecutor")]
    public async Task Same_full_name_in_a_foreign_assembly_is_not_the_owning_marker(string executor)
    {
        CSharpCompilation counterfeit = Compile("Foreign.QueryMarker", """
            namespace OrderPro.Modules.Customers.Infrastructure;
            public sealed class CustomersQueryModule;
            """);
        string source = $$"""
            extern alias fake;
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
            using CounterfeitMarker = fake::OrderPro.Modules.Customers.Infrastructure.CustomersQueryModule;

            namespace OrderPro.Modules.Customers.Infrastructure;
            internal sealed class Probe
            {
                public void Read({{executor}}<CounterfeitMarker> executor) { }
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, counterfeit.ToMetadataReference(aliases: ["fake"]));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP003" && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public async Task Actual_customers_query_and_checkout_executors_are_allowed()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

            namespace OrderPro.Modules.Customers.Infrastructure;
            internal sealed class Probe
            {
                public void Checkout(IReadTransactionExecutor<CustomersQueryModule> executor) { }
                public Task<int> Read(IDapperQueryExecutor<CustomersQueryModule> executor, CancellationToken ct) =>
                    executor.QuerySingleAsync<int>(QueryConsistency.Strong, "Customers.Probe", "SELECT 1", null, ct);
            }
            """;
        Assert.Empty(await AnalyzeAsync(source));
    }

    [Fact]
    public void Configuration_uses_the_actual_marker_and_does_not_keep_the_retired_repository_registrar()
    {
        Dictionary<string, string> settings = ReadConfiguration();
        Assert.Equal(typeof(CustomersQueryModule).FullName, settings["orderpro_persistence_query_module"]);
        Assert.DoesNotContain("CustomersCommandRepositoryRegistration", settings["orderpro_persistence_context_owners"], StringComparison.Ordinal);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, params MetadataReference[] extra)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        CSharpCompilation compilation = Compile("OrderPro.Modules.Customers.Infrastructure", source, extra);
        Assert.DoesNotContain(compilation.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        return await compilation.WithAnalyzers([new PersistenceAnalyzer()], new AnalyzerOptions([], new ConfigProvider(ReadConfiguration())))
            .GetAnalyzerDiagnosticsAsync(ct);
    }

    private static CSharpCompilation Compile(string assembly, string source, params MetadataReference[] extra)
    {
        string runtime = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = runtime.Split(Path.PathSeparator)
            .Append(typeof(CustomersQueryModule).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        return CSharpCompilation.Create(assembly,
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references.Concat(extra), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static Dictionary<string, string> ReadConfiguration()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return File.ReadAllLines(Path.Combine(root.FullName, "src", "Modules", "Customers", "src", "CustomersPersistence.globalconfig"))
            .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
    }

    private sealed class ConfigProvider(Dictionary<string, string> values) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Settings(values);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class Settings(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
    }
}
