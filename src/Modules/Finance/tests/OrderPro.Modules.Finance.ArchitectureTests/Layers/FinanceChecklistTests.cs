using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Infrastructure.Database;
using OrderPro.Modules.Finance.PublicApi;

namespace OrderPro.Modules.Finance.ArchitectureTests.Layers;

public sealed class FinanceChecklistTests
{
    private const string ProjectPrefix = "OrderPro.Modules.Finance.";
    private static readonly string Source = FindSource();

    [Fact]
    public void Every_domain_command_port_inherits_the_shared_contract_and_resolves_to_its_scoped_repository()
    {
        Type[] types = typeof(Invoice).Assembly.GetTypes();
        Type[] ports = [.. types.Where(type => type.IsInterface && type.Name.EndsWith("Repository", StringComparison.Ordinal))];
        Assert.Equal(11, ports.Length);
        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddFinanceModule(configuration);
        foreach (Type port in ports)
        {
            Assert.EndsWith("CommandRepository", port.Name, StringComparison.Ordinal);
            Type generic = Assert.Single(port.GetInterfaces(), candidate => candidate.IsGenericType
                && candidate.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type[] arguments = generic.GetGenericArguments();
            Assert.Equal(typeof(Guid), arguments[1]);
            Assert.DoesNotContain(port.GetMethods(), method => method.Name is "GetAsync" or "Insert" or "Delete");
            ServiceDescriptor registration = Assert.Single(services, descriptor => descriptor.ServiceType == port);
            Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
            Type repository = Assert.IsAssignableFrom<Type>(registration.ImplementationType);
            Assert.Equal(typeof(GenericCommandRepository<,,>).MakeGenericType(arguments[0], arguments[1], typeof(FinanceDbContext)),
                repository.BaseType);
            Assert.Equal(typeof(CommandRepositoryContext<FinanceDbContext>),
                Assert.Single(Assert.Single(repository.GetConstructors()).GetParameters()).ParameterType);
            string path = FindFile("Infrastructure", $"{repository.Name}.cs");
            Assert.Equal("Commands", Path.GetFileName(Path.GetDirectoryName(path)));
        }

        ServiceDescriptor facade = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IFinanceApi));
        Assert.Equal(ServiceLifetime.Scoped, facade.Lifetime);
        Assert.Same(FinanceModule.ApplicationAssembly, facade.ImplementationType?.Assembly);
    }

    [Fact]
    public void Persisted_types_and_complex_domain_files_have_their_owning_locations()
    {
        Type[] entities = [.. typeof(Invoice).Assembly.GetTypes().Where(type => type.BaseType is { IsGenericType: true } parent
            && (parent.GetGenericTypeDefinition() == typeof(Entity<>) || parent.GetGenericTypeDefinition() == typeof(AggregateRoot<>)))];
        Assert.Equal(14, entities.Length);
        Type[] roots = [.. entities.Where(type => type.BaseType!.GetGenericTypeDefinition() == typeof(AggregateRoot<>))];
        string[] expectedRoots = ["CreditNote", "Invoice", "ReconciliationRun", "Wallet", "WalletLedger", "WalletTopUpRequest", "WalletTransaction"];
        Assert.Equal(expectedRoots.Order(StringComparer.Ordinal), roots.Select(type => type.Name).Order(StringComparer.Ordinal));
        Assert.All(entities, entity => Assert.Equal(typeof(Guid), Assert.Single(entity.BaseType!.GetGenericArguments())));

        string[] aggregateFiles = [
            "Invoice.cs", "InvoiceErrors.cs", "IInvoiceCommandRepository.cs",
            "CreditNote.cs", "CreditNoteErrors.cs", "ICreditNoteCommandRepository.cs",
            "ReconciliationRun.cs", "ReconciliationErrors.cs", "IReconciliationRunCommandRepository.cs"
        ];
        Assert.All(aggregateFiles, file => Assert.Equal("Aggregate", Path.GetFileName(Path.GetDirectoryName(FindFile("Domain", file)))));
        Assert.Equal("InvoiceLines", Path.GetFileName(Path.GetDirectoryName(FindFile("Domain", "InvoiceLine.cs"))));
        Assert.Equal("CreditNoteLines", Path.GetFileName(Path.GetDirectoryName(FindFile("Domain", "CreditNoteLine.cs"))));
        Assert.Equal("ReconciliationIssues", Path.GetFileName(Path.GetDirectoryName(FindFile("Domain", "ReconciliationIssue.cs"))));
        Assert.Equal("Events", Path.GetFileName(Path.GetDirectoryName(FindFile("Domain", "InvoiceIssuedDomainEvent.cs"))));
        Assert.Equal("Invoices", Path.GetFileName(Path.GetDirectoryName(FindFile("IntegrationEvents", "InvoiceIssuedIntegrationEvent.cs"))));
        Assert.Equal("Portal", Path.GetFileName(Path.GetDirectoryName(FindFile("PublicApi", "IFinanceApi.cs"))));
    }

    [Theory]
    [InlineData("Domain")]
    [InlineData("PublicApi")]
    [InlineData("IntegrationEvents")]
    [InlineData("Application", "Domain", "IntegrationEvents", "PublicApi", "OrderPro.Modules.Customers.PublicApi")]
    [InlineData("Infrastructure", "Application")]
    [InlineData("Presentation", "Application", "IntegrationEvents")]
    [InlineData("Bootstrapper", "Application", "Infrastructure", "Presentation", "PublicApi")]
    public void Module_project_references_follow_the_approved_layer_graph(string layer, params string[] expected)
    {
        string path = FindFile(layer, $"{ProjectPrefix}{layer}.csproj");
        string[] actual = [.. XDocument.Load(path).Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension((string)reference.Attribute("Include")!))
            .Where(reference => reference.StartsWith("OrderPro.Modules.", StringComparison.Ordinal))];
        Assert.Equal(expected.Select(name => name.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) ? name : ProjectPrefix + name)
            .Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    private static string FindFile(string layer, string file) =>
        Assert.Single(Directory.EnumerateFiles(Path.Combine(Source, ProjectPrefix + layer), file, SearchOption.AllDirectories));

    private static string FindSource()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }
        return Path.Combine((root ?? throw new InvalidOperationException("Find the OrderPro repository before running layout tests.")).FullName,
            "src", "Modules", "Finance", "src");
    }
}
