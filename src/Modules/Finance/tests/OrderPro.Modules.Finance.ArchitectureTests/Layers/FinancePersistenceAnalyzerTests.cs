using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Analyzers;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Bootstrapper;

namespace OrderPro.Modules.Finance.ArchitectureTests.Layers;

public sealed class FinancePersistenceAnalyzerTests
{
    [Fact]
    public void Shared_executor_owns_the_three_historical_receipt_handlers()
    {
        Type[] types = FinanceModule.ApplicationAssembly.GetTypes();
        Assert.Equal(27, types.Count(type => type.GetInterfaces().Any(contract => contract.IsGenericType
            && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))));
        Assert.Equal(23, types.Count(type => type.GetInterfaces().Any(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))));
        Type[] parameters = [.. types.SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType)];
        Assert.Equal(3, parameters.Count(type => type == typeof(IBusinessIdempotency<FinanceWriteModule>)));
        Assert.DoesNotContain(parameters, type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IBusinessIdempotencyStore<>));

        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=test_writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=test_reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddFinanceModule(configuration);
        ServiceDescriptor executor = Assert.Single(services, registration => registration.ServiceType == typeof(IBusinessIdempotency<FinanceWriteModule>));
        Assert.Equal(ServiceLifetime.Scoped, executor.Lifetime);
        Assert.Equal(typeof(GenericBusinessIdempotency<FinanceWriteModule>), executor.ImplementationType);
    }

    [Fact]
    public async Task Resolved_direct_save_context_connection_and_messaging_bypasses_are_errors()
    {
        const string source = """
            using System;
            using System.Data.Common;
            using System.Linq;
            using Microsoft.EntityFrameworkCore;
            using Microsoft.EntityFrameworkCore.Internal;
            using Microsoft.Extensions.Configuration;
            using Dapper;
            using MassTransit;
            using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

            namespace OrderPro.Modules.Finance.Application
            {
                internal sealed class Bad
                {
                    public IQueryable<int> Leak() => throw new InvalidOperationException();

                    public void Run(object value, DbConnection connection, IConfiguration configuration, IPublishEndpoint endpoint)
                    {
                        var context = (DbContext)value;
                        context.SaveChanges();
                        Func<bool, int> save = context.SaveChanges;
                        _ = context.SaveChangesAsync();
                        _ = context.SaveChangesAsync(false);
                        ((IDbContextDependencies)value).StateManager.SaveChanges(true);
                        _ = context.Database.ExecuteSqlRaw("SELECT 1");
                        _ = connection.Query<int>("SELECT 1");
                        _ = connection.BeginTransaction();
                        _ = configuration["ConnectionStrings:WriteDatabase"];
                        _ = endpoint.Publish(new object());
                    }

                    public void RestoreLegacy(ModelBuilder model) => model.MapModuleConsumerOutbox("finance");
                }
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        foreach (string id in new[] { "OPP001", "OPP002", "OPP003", "OPP004", "OPP005", "OPP006", "OPP007", "OPP008", "OPP012" })
        {
            Assert.Contains(diagnostics, diagnostic => diagnostic.Id == id && diagnostic.Severity == DiagnosticSeverity.Error);
        }

        Assert.Equal(5, diagnostics.Count(diagnostic => diagnostic.Id == "OPP001"));
    }

    [Fact]
    public async Task Wrong_query_module_and_missing_batch_consistency_are_errors()
    {
        const string source = """
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

            namespace OrderPro.Modules.Finance.Infrastructure
            {
                internal sealed class FinanceQueryModule {}
                internal sealed class OtherQueryModule {}
                internal sealed class Bad
                {
                    public void WrongModule(IDapperQueryExecutor<OtherQueryModule> executor) {}
                    public void NoPolicy(IDapperQueryExecutor<FinanceQueryModule> executor) =>
                        _ = executor.QueryBatchAsync(default, "finance.Probe", "SELECT 1", null, QueryResultSet.Read<int>(), default);
                }
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP003");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP009");
    }

    [Fact]
    public async Task Approved_parameter_binding_executor_and_unit_of_work_compile_cleanly()
    {
        const string source = """
            using Dapper;
            using System.Threading;
            using System.Threading.Tasks;
            using OrderPro.BuildingBlocks.Application.Data;
            using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
            using OrderPro.Modules.Finance.Application.Abstractions.Data;

            namespace OrderPro.Modules.Finance.Infrastructure
            {
                internal sealed class FinanceQueryModule {}
                internal sealed class Valid
                {
                    public async Task Read(IDapperQueryExecutor<FinanceQueryModule> executor, CancellationToken token)
                    {
                        var parameters = new DynamicParameters();
                        parameters.Add("Value", 1);
                        parameters.AddDynamicParams(new { Other = 2 });
                        await executor.QueryBatchAsync(QueryConsistency.Eventual, "finance.Probe",
                            "SELECT @Value", parameters, QueryResultSet.Read<int>(), token);
                    }

                    public Task Write(IUnitOfWork unitOfWork, CancellationToken token) => unitOfWork.SaveChangesAsync(token);
                }
            }
            """;

        Assert.Empty(await AnalyzeAsync(source));
    }

    [Fact]
    public void Finance_source_and_analyzer_config_do_not_suppress_persistence_errors()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string source = Path.Combine(root.FullName, "src", "Modules", "Finance", "src");
        string[] rules = [.. new PersistenceAnalyzer().SupportedDiagnostics.Select(rule => rule.Id)];
        foreach (string file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(source, file).Split(Path.DirectorySeparatorChar).Any(part =>
                part is "bin" or "obj" or "Migrations")))
        {
            SyntaxNode syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(file), cancellationToken: token).GetRoot(token);
            Assert.DoesNotContain(syntax.DescendantTrivia(descendIntoTrivia: true).Select(trivia => trivia.GetStructure())
                .OfType<PragmaWarningDirectiveTriviaSyntax>(), pragma =>
                    pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
                    && (pragma.ErrorCodes.Count == 0 || pragma.ErrorCodes.Any(code =>
                        rules.Contains(code.ToString(), StringComparer.OrdinalIgnoreCase))));
            Assert.DoesNotContain(syntax.DescendantNodes().OfType<AttributeSyntax>(), attribute =>
                attribute.Name.ToString().Contains("SuppressMessage", StringComparison.Ordinal)
                && attribute.DescendantTokens().Any(argument =>
                    rules.Any(rule => argument.ValueText.StartsWith(rule, StringComparison.OrdinalIgnoreCase))));
        }

        string config = File.ReadAllText(Path.Combine(source, "FinancePersistence.globalconfig"));
        Assert.DoesNotMatch(@"(?im)^\s*dotnet_(?:diagnostic\.OPP\d+|analyzer_diagnostic(?:\.category-Persistence)?)\.severity\s*=\s*(?!error\b)\w+", config);
        string registration = File.ReadAllText(Path.Combine(source, "Directory.Build.props"));
        Assert.Contains(System.Xml.Linq.XDocument.Parse(registration).Descendants("ProjectReference"),
            reference => (string?)reference.Attribute("OutputItemType") == "Analyzer");
        Assert.DoesNotMatch(@"(?i)<(?:RunAnalyzers|RunAnalyzersDuringBuild|EnableNETAnalyzers)>\s*false\s*<", registration);
    }

    [Fact]
    public async Task Idempotency_opt_in_rejects_wrong_marker_raw_store_and_local_technical_policies()
    {
        const string source = """
            using Microsoft.EntityFrameworkCore.Metadata.Builders;
            using FluentValidation;
            using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.Modules.Finance.Application.Abstractions.Data;

            namespace OrderPro.Modules.Finance.Application;

            public sealed class BadIdempotency
            {
                public IBusinessIdempotency<string> WrongMarker => null!;
                public object Reserve(IBusinessIdempotencyStore<FinanceWriteModule> store) => store.ReserveAsync(null!, default);
                public string Normalize(Request request) => request.IdempotencyKey.Trim();
                public object Map(EntityTypeBuilder<IdempotencyRecord> model) => model.Property(row => row.Fingerprint).HasMaxLength(64);
                public bool IsVersionedFingerprint(string value) => value.StartsWith("v2:", System.StringComparison.Ordinal);
            }

            public sealed record Request(string IdempotencyKey);
            public sealed class BadValidator : AbstractValidator<Request>
            {
                public BadValidator() => RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, "OrderPro.Modules.Finance.Application");
        foreach (string code in new[] { "OPP010", "OPP013", "OPP014", "OPP015", "OPP016", "OPP017" })
        {
            Assert.True(diagnostics.Any(diagnostic => diagnostic.Id == code && diagnostic.Severity == DiagnosticSeverity.Error),
                $"Expected {code}. Actual: {string.Join(", ", diagnostics.Select(diagnostic => diagnostic.Id))}");
        }
    }

    [Fact]
    public async Task Approved_definition_validator_and_typed_executor_compile_cleanly()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using FluentValidation;
            using OrderPro.BuildingBlocks.Application.Idempotency;
            using OrderPro.BuildingBlocks.Application.Validation;
            using OrderPro.BuildingBlocks.Domain;
            using OrderPro.Modules.Finance.Application.Abstractions.Data;

            namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

            public static class FinanceOperations
            {
                public static IdempotencyExecution<FinanceWriteModule, Result> Define(string key) =>
                    IdempotencyExecution<FinanceWriteModule>.Receipt(
                        new("void_invoice", IdempotencyKey.Create(key).Value,
                            BusinessIdempotencyFingerprint.UpgradeJsonValue(new { Reason = "fixture" })),
                        IdempotencyStorage.NoResponse());
            }

            public sealed record Request(string IdempotencyKey);
            public sealed class GoodValidator : AbstractValidator<Request>
            {
                public GoodValidator() => RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey(140);
            }

            public sealed class Good
            {
                public Task<Result> Run(IBusinessIdempotency<FinanceWriteModule> executor, Request request, CancellationToken token) =>
                    executor.ExecuteAsync(FinanceOperations.Define(request.IdempotencyKey), _ => Task.FromResult(Result.Success()), token);
            }
            """;

        Assert.Empty(await AnalyzeAsync(source, "OrderPro.Modules.Finance.Application"));
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, string assemblyName = "OrderPro.Modules.Finance.Infrastructure")
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string assemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = assemblies.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(assemblyName,
            [CSharpSyntaxTree.ParseText(source, cancellationToken: token)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.DoesNotContain(compilation.GetDiagnostics(token), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        string configPath = Path.Combine(AppContext.BaseDirectory, "FinancePersistence.globalconfig");
        string[] lines = await File.ReadAllLinesAsync(configPath, token);
        var config = new FinanceAnalyzerOptions(lines);
        return await compilation.WithAnalyzers([new PersistenceAnalyzer()], new AnalyzerOptions([], config))
            .GetAnalyzerDiagnosticsAsync(token);
    }

    private sealed class FinanceAnalyzerOptions(string[] lines) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new GlobalSettings(lines);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class GlobalSettings(string[] lines) : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _values = lines
            .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);

        public override bool TryGetValue(string key, out string value) =>
            _values.TryGetValue(key, out value!);
    }
}
