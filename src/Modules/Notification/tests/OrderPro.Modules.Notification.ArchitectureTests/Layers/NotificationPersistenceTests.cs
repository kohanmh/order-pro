using System.Collections.Immutable;
using System.Reflection;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Analyzers;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.ArchitectureTests.Layers;

public sealed class NotificationPersistenceTests
{
    [Fact]
    public async Task Bootstrapper_discovers_all_versioned_notification_endpoints()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused";
        builder.Configuration["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused";
        builder.Services.AddApplication([NotificationModule.ApplicationAssembly]);
        builder.Services.AddNotificationModule(builder.Configuration);
        await using WebApplication app = builder.Build();
        ApiVersionSet versions = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(versions));
        RouteEndpoint[] routes = [.. ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()];
        Assert.Equal(10, routes.Length);
        Assert.Equal(6, routes.Count(route => route.Metadata.GetMetadata<IAuthorizeData>() is not null));
        Assert.Equal(4, routes.Count(route => route.Metadata.GetMetadata<IAllowAnonymous>() is not null));
        Assert.All(routes, route => Assert.NotNull(route.Metadata.GetMetadata<ApiVersionMetadata>()));
    }

    [Fact]
    public void Bootstrapper_wires_the_owned_command_and_query_boundaries()
    {
        Assert.Equal(typeof(AggregateRoot<Guid>), typeof(Delivery).BaseType);
        Assert.Equal(typeof(IDeliveryCommandRepository),
            Assert.Single(typeof(Delivery).Assembly.GetTypes(), type => type.IsInterface && type.Name.EndsWith("Repository", StringComparison.Ordinal)));
        Assert.Equal(typeof(IGenericCommandRepository<Delivery, Guid>), Assert.Single(typeof(IDeliveryCommandRepository).GetInterfaces()));
        Assert.Equal(typeof(ModuleDbContext), typeof(NotificationDbContext).BaseType);
        Assert.DoesNotContain(typeof(NotificationDbContext).GetProperties(BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.DeclaredOnly), property => property.PropertyType.IsGenericType &&
            property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));

        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddNotificationModule(configuration);
        Type repository = Assert.IsAssignableFrom<Type>(Assert.Single(services,
            registration => registration.ServiceType == typeof(IDeliveryCommandRepository)).ImplementationType);
        Assert.Equal(typeof(GenericCommandRepository<Delivery, Guid, NotificationDbContext>), repository.BaseType);
        Assert.Equal(typeof(CommandRepositoryContext<NotificationDbContext>),
            Assert.Single(Assert.Single(repository.GetConstructors()).GetParameters()).ParameterType);
        Assert.Equal(typeof(EfUnitOfWork<NotificationDbContext>), Assert.Single(services,
            registration => registration.ServiceType == typeof(IUnitOfWork)).ImplementationType?.BaseType);
        Assert.Equal(NotificationModule.ApplicationAssembly, Assert.Single(services,
            registration => registration.ServiceType == typeof(INotificationApi)).ImplementationType?.Assembly);
        Assert.DoesNotContain(typeof(NotificationDbContext).Assembly.GetReferencedAssemblies(),
            reference => reference.Name == "OrderPro.Modules.Notification.Presentation");

        Type queries = Assert.Single(typeof(NotificationDbContext).Assembly.GetTypes(), type => type.Name == "DeliveryAdminQueryRepository");
        Type executor = Assert.Single(Assert.Single(queries.GetConstructors()).GetParameters()).ParameterType;
        Assert.Equal(typeof(IDapperQueryExecutor<>), executor.GetGenericTypeDefinition());
        Assert.Equal("NotificationQueryModule", Assert.Single(executor.GetGenericArguments()).Name);
    }

    [Fact]
    public async Task Delivery_lease_owner_cannot_run_arbitrary_sql()
    {
        const string changed = """
            using Microsoft.EntityFrameworkCore;
            namespace OrderPro.Modules.Notification.Infrastructure.Database;
            public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
            {
                public object ClaimDueAsync() => Database.SqlQuery<int>($"UPDATE [identity].[Users] SET [Status] = 0");
            }
            """;
        CancellationToken ct = TestContext.Current.CancellationToken;
        string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = platformAssemblies.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compiler = CSharpCompilation.Create("OrderPro.Modules.Notification.Infrastructure",
            [CSharpSyntaxTree.ParseText(changed, cancellationToken: ct)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compiler.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        string[] settings = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "NotificationPersistence.globalconfig"), ct);
        ImmutableArray<Diagnostic> diagnostics = await compiler.WithAnalyzers([new PersistenceAnalyzer()],
            new AnalyzerOptions([], new ModuleOptions(settings))).GetAnalyzerDiagnosticsAsync(ct);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "OPP006" && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Analyzer_checks_real_symbols_for_shared_save_and_direct_save(bool compliant)
    {
        const string approved = """
            using System.Threading;
            using System.Threading.Tasks;
            using OrderPro.Modules.Notification.Application.Abstractions.Data;
            namespace OrderPro.Modules.Notification.Application;
            internal static class Probe
            {
                public static Task Save(IUnitOfWork owner, CancellationToken ct) => owner.SaveChangesAsync(ct);
            }
            """;
        const string bypass = """
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            namespace OrderPro.Modules.Notification.Application;
            internal static class Probe
            {
                public static Task<int> Save(object db, CancellationToken ct) => ((DbContext)db).SaveChangesAsync(false, ct);
            }
            """;
        CancellationToken ct = TestContext.Current.CancellationToken;
        string platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = platformAssemblies.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compiler = CSharpCompilation.Create("OrderPro.Modules.Notification.Application",
            [CSharpSyntaxTree.ParseText(compliant ? approved : bypass, cancellationToken: ct)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.DoesNotContain(compiler.GetDiagnostics(ct), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        string[] settings = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, "NotificationPersistence.globalconfig"), ct);
        ImmutableArray<Diagnostic> findings = await compiler.WithAnalyzers([new PersistenceAnalyzer()],
            new AnalyzerOptions([], new ModuleOptions(settings))).GetAnalyzerDiagnosticsAsync(ct);
        if (compliant)
        {
            Assert.Empty(findings);
        }
        else
        {
            Assert.Contains(findings, diagnostic => diagnostic.Id == "OPP001" && diagnostic.Severity == DiagnosticSeverity.Error);
        }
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
