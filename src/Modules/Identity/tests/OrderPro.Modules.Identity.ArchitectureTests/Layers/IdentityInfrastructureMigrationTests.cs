using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Analyzers;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Identity.PublicApi.Notifications;

namespace OrderPro.Modules.Identity.ArchitectureTests.Layers;

public sealed class IdentityInfrastructureMigrationTests
{
    [Fact]
    public void Bootstrapper_wires_all_generic_command_and_typed_query_ports()
    {
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddLogging().AddIdentityModule(config);
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        Type[] ports = [.. typeof(User).Assembly.GetTypes().Where(type => type.IsInterface &&
            type.GetInterfaces().Any(contract => contract.IsGenericType &&
                contract.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>)))];
        Assert.Equal(10, ports.Length);
        foreach (Type port in ports)
        {
            Type generic = Assert.Single(port.GetInterfaces(), contract => contract.IsGenericType &&
                contract.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type[] args = generic.GetGenericArguments();
            Type implementation = scope.ServiceProvider.GetRequiredService(port).GetType();
            Assert.Equal(typeof(GenericCommandRepository<,,>).MakeGenericType(args[0], args[1], typeof(IdentityDbContext)),
                implementation.BaseType);
            Assert.Contains(Assert.Single(implementation.GetConstructors()).GetParameters(),
                parameter => parameter.ParameterType == typeof(CommandRepositoryContext<IdentityDbContext>));
        }
        Assert.Equal(typeof(EfUnitOfWork<IdentityDbContext>), scope.ServiceProvider.GetRequiredService<IUnitOfWork>().GetType().BaseType);

        Type[] queries = [.. typeof(IdentityDbContext).Assembly.GetTypes().Where(type => !type.IsAbstract &&
            type.GetConstructors().Any(constructor => constructor.GetParameters().Any(parameter =>
                parameter.ParameterType.IsGenericType &&
                parameter.ParameterType.GetGenericTypeDefinition() == typeof(IDapperQueryExecutor<>))))];
        Assert.Equal(8, queries.Length);
        foreach (Type repository in queries)
        {
            Type port = Assert.Single(repository.GetInterfaces(), contract => contract.Assembly == IdentityModule.ApplicationAssembly);
            Assert.Equal(repository, scope.ServiceProvider.GetRequiredService(port).GetType());
        }
        Type[] apiPorts = [typeof(IIdentityUserDirectoryApi), typeof(IIdentityCategoryGrantApi),
            typeof(IIdentityRuntimeSettingsApi), typeof(IIdentityPostalInquiryApi), typeof(IIdentityNotificationDirectoryApi)];
        foreach (Type port in apiPorts)
        {
            Assert.Single(services, descriptor => descriptor.ServiceType == port && descriptor.Lifetime == ServiceLifetime.Scoped);
        }
        Assert.NotEqual(typeof(IdentityModule).Assembly, IdentityModule.ApplicationAssembly);
        Assert.DoesNotContain(typeof(IdentityDbContext).Assembly.GetReferencedAssemblies(), assembly =>
            assembly.Name == "OrderPro.Modules.Identity.Presentation");
        Assert.DoesNotContain(IdentityModule.ApplicationAssembly.GetReferencedAssemblies(), assembly =>
            assembly.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient");
    }

    [Fact]
    public void All_layer_paths_are_concept_owned_and_no_legacy_api_remains()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }
        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "Identity", "src");
        string[] concepts = ["Users", "Roles", "Devices", "Otps", "Sessions"];
        foreach (string concept in concepts)
        {
            Assert.Contains(Directory.GetFiles(Path.Combine(module, "OrderPro.Modules.Identity.Domain", concept, "Aggregate"), "*.cs"),
                path => Path.GetFileName(path).StartsWith('I')
                    && path.EndsWith("CommandRepository.cs", StringComparison.Ordinal));
        }
        string infra = Path.Combine(module, "OrderPro.Modules.Identity.Infrastructure");
        string[] repositories = Directory.GetFiles(infra, "*CommandRepository.cs", SearchOption.AllDirectories);
        Assert.Equal(10, repositories.Length);
        Assert.All(repositories, path => Assert.Equal("Commands", Directory.GetParent(path)!.Name));
        string[] queryRepos = Directory.GetFiles(infra, "*QueryRepository.cs", SearchOption.AllDirectories);
        Assert.Equal(8, queryRepos.Length);
        Assert.All(queryRepos, path => Assert.Equal("Queries", Directory.GetParent(path)!.Name));
        string app = Path.Combine(module, "OrderPro.Modules.Identity.Application");
        Assert.True(File.Exists(Path.Combine(app, "Abstractions", "Data", "IUnitOfWork.cs")));
        Assert.True(File.Exists(Path.Combine(app, "Settings", "Queries", "GetRuntimeSettingValues", "GetRuntimeSettingValuesQuery.cs")));
        Assert.True(File.Exists(Path.Combine(app, "Sessions", "Commands", "SwitchBusinessContext", "SwitchBusinessContextCommand.cs")));
        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.Identity.Presentation", "Users", "Commands", "RegisterUser.cs")));
        Assert.True(File.Exists(Path.Combine(module, "OrderPro.Modules.Identity.IntegrationEvents", "Users", "UserRegisteredIntegrationEvent.cs")));
        Assert.Empty(Directory.GetFiles(Path.Combine(module, "OrderPro.Modules.Identity.PublicApi"), "IIdentityApi.cs", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(Path.Combine(module, "OrderPro.Modules.Identity.Presentation"), "IdempotentRequestAttribute.cs", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Otp_context_only_allows_the_exact_conditional_mutation(bool approved)
    {
        const string source = """
            using System;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            using OrderPro.Modules.Identity.Domain.Otps;
            namespace OrderPro.Modules.Identity.Infrastructure.Otps
            {
                public interface IOtpAtomicOperations
                {
                    Task<int> ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken);
                }
            }
            namespace OrderPro.Modules.Identity.Infrastructure.Database
            {
                public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options), Otps.IOtpAtomicOperations
                {
                    Task<int> Otps.IOtpAtomicOperations.ConsumeAsync(Guid id, string codeHash, DateTime nowUtc, CancellationToken cancellationToken) =>
                        Set<OtpCode>().Where(code => code.Id == id && code.CodeHash == codeHash && !code.IsUsed && code.ExpiresAtUtc > nowUtc)
                            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.IsUsed, true), cancellationToken);
                }
            }
            """;
        string candidate = approved ? source : source.Replace(" && code.ExpiresAtUtc > nowUtc", "", StringComparison.Ordinal);
        ImmutableArray<Diagnostic> findings = await AnalyzeAsync(candidate, "OrderPro.Modules.Identity.Infrastructure");
        if (approved)
        {
            Assert.DoesNotContain(findings, diagnostic => diagnostic.Id == "OPP006");
        }
        else
        {
            Assert.Contains(findings, diagnostic => diagnostic.Id == "OPP006");
        }
    }

    [Theory]
    [InlineData("OPP001", """
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;
        namespace OrderPro.Modules.Identity.Application;
        internal static class Probe
        {
            public static Task<int> Save(DbContext db, CancellationToken ct) => db.SaveChangesAsync(false, ct);
        }
        """)]
    [InlineData("OPP013", """
        using OrderPro.BuildingBlocks.Application.Idempotency;
        using OrderPro.Modules.Identity.Application.Abstractions.Data;
        namespace OrderPro.Modules.Identity.Application;
        internal sealed class Probe(IBusinessIdempotencyStore<IdentityWriteModule> store)
        {
            public object Store => store;
        }
        """)]
    public async Task Application_cannot_bypass_shared_persistence(string expected, string source)
    {
        Assert.Contains(await AnalyzeAsync(source, "OrderPro.Modules.Identity.Application"),
            diagnostic => diagnostic.Id == expected && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, string name)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = platformAssemblies.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compiler = CSharpCompilation.Create(name,
            [CSharpSyntaxTree.ParseText(source, cancellationToken: ct)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compiler.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        string[] settings = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "IdentityPersistence.globalconfig"), ct);
        return await compiler.WithAnalyzers([new PersistenceAnalyzer()],
            new AnalyzerOptions([], new ModuleOptions(settings))).GetAnalyzerDiagnosticsAsync(ct);
    }

    private sealed class ModuleOptions(string[] settings) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new ModuleSettings(settings);
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private sealed class ModuleSettings(string[] settings) : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _settings = settings.Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(pair => pair.Length == 2).ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
        public override bool TryGetValue(string key, out string value) => _settings.TryGetValue(key, out value!);
    }
}