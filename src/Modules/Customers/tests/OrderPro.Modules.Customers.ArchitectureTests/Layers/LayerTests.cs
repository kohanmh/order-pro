using NetArchTest.Rules;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.ArchitectureTests.Layers;

public class LayerTests : BaseTest
{
    [Fact]
    public void Customers_only_uses_HTTP_for_the_external_geocoding_provider()
    {
        using var module = Mono.Cecil.ModuleDefinition.ReadModule(InfrastructureAssembly.Location);
        string[] senders = [.. module.GetTypes()
            .Where(type => type.Methods.Where(method => method.HasBody)
                .SelectMany(method => method.Body.Instructions)
                .Select(instruction => instruction.Operand)
                .OfType<Mono.Cecil.MethodReference>()
                .Any(call => call.DeclaringType.FullName is "System.Net.Http.HttpClient"
                    or "System.Net.Http.Json.HttpClientJsonExtensions" or "System.Net.Http.IHttpClientFactory"
                    or "System.Net.Http.HttpMessageInvoker" or "System.Net.WebClient"
                    && call.Name is not ("set_Timeout" or "set_BaseAddress")))
            .Select(type => type.DeclaringType?.Name ?? type.Name)
            .Distinct()];

        Assert.Equal(["NeshanStoreAddressLookup"], senders);
        foreach (System.Reflection.Assembly assembly in new[] { ApplicationAssembly, InfrastructureAssembly })
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
                reference.Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true
                && !reference.Name.StartsWith("OrderPro.Modules.Customers.", StringComparison.Ordinal)
                && !reference.Name.EndsWith(".PublicApi", StringComparison.Ordinal)
                && !reference.Name.EndsWith(".IntegrationEvents", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Internal_consumers_use_customers_contracts()
    {
        string root = FindSolutionRoot();
        string modules = Path.Combine(root, "src", "Modules");
        string outgoing = Path.Combine(modules, "Customers", "src");
        foreach (string sourceFile in Directory.EnumerateFiles(outgoing, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")))
        {
            string sourceText = File.ReadAllText(sourceFile);
            Assert.DoesNotContain("v1/pricing/", sourceText);
            Assert.DoesNotContain("v1/ordering/", sourceText);
            if (Path.GetFileName(sourceFile) is not ("NeshanStoreAddressLookup.cs" or "DependencyInjection.cs"))
            {
                Assert.DoesNotContain("HttpClient", sourceText);
                Assert.DoesNotContain("HttpRequestMessage", sourceText);
            }
        }

        string manifest = Path.Combine(modules, "Customers", "tests", "OrderPro.Modules.Customers.ContractTests", "customers-http-contract.txt");
        string[] prefixes = [.. File.ReadLines(manifest)
            .Select(line => line.Split(' ')[1].Split('/'))
            .Select(parts => parts[2] is "me" or "intelligence" ? parts[2] + "/" + parts[3] : parts[2])
            .Distinct().Select(System.Text.RegularExpressions.Regex.Escape)];
        var customersUrl = new System.Text.RegularExpressions.Regex(
            "\"(?:https?://[^/\"]+/|/)?(?:api/)?v[0-9]+/(?:" + string.Join("|", prefixes) + ")(?=[/?\"])");
        var customersSql = new System.Text.RegularExpressions.Regex(
            @"(?i)\b(from|join|update|into|merge)\s+\[?customers\]?\.");
        Assert.Null(typeof(ICustomerDirectoryApi).Assembly.GetType("OrderPro.Modules.Customers.PublicApi.ICustomerApi"));
        foreach (string module in Directory.GetDirectories(modules))
        {
            string source = Path.Combine(module, "src");
            if (Path.GetFileName(module) == "Customers" || !Directory.Exists(source))
            {
                continue;
            }

            foreach (string path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path) is ".cs" or ".csproj"
                    && !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")))
            {
                string code = File.ReadAllText(path);
                Assert.DoesNotContain("OrderPro.Modules.Customers.Application", code);
                Assert.DoesNotContain("OrderPro.Modules.Customers.Infrastructure", code);
                Assert.DoesNotContain("OrderPro.Modules.Customers.Domain", code);
                Assert.DoesNotContain("ICustomerApi", code);
                Assert.DoesNotContain("CustomersDbContext", code);
                Assert.False(customersSql.IsMatch(code), path);
                Assert.False(customersUrl.IsMatch(code), path);
            }
        }
    }

    [Fact]
    public void Projects_reachable_from_Customers_have_no_reference_cycle()
    {
        string customers = Path.Combine(FindSolutionRoot(), "src", "Modules", "Customers", "src");
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var path = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string project in Directory.EnumerateFiles(customers, "*.csproj", SearchOption.AllDirectories))
        {
            Visit(project);
        }

        void Visit(string project)
        {
            Assert.True(path.Add(project), $"Project reference cycle at {project}");
            if (visited.Add(project))
            {
                foreach (System.Xml.Linq.XElement reference in System.Xml.Linq.XDocument.Load(project).Descendants("ProjectReference"))
                {
                    string include = (string)reference.Attribute("Include")!;
                    Visit(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!,
                        include.Replace('\\', Path.DirectorySeparatorChar))));
                }
            }

            path.Remove(project);
        }
    }

    private static string FindSolutionRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrderPro.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }

    [Fact]
    public void Caller_directory_operations_check_the_authenticated_subject_or_permission()
    {
        using var module = Mono.Cecil.ModuleDefinition.ReadModule(ApplicationAssembly.Location);
        Mono.Cecil.TypeDefinition facade = module.GetType("OrderPro.Modules.Customers.Application.PublicApi.CustomerApi");
        string[] operations = ["GetScopedCustomerNamesAsync", "GetScopedStoreNamesAsync", "CanCurrentUserAccessStoreAsync",
            "ValidateCampaignCategoriesAsync", "ResolveCampaignUsersAsync", "GetAuthorizedCustomerCategoryNamesAsync",
            "GetAuthorizedStoreCategoryNamesAsync", "GetDirectoryCustomerAsync", "GetDirectoryStoreAsync",
            "ListDirectoryCustomersAsync", "ListDirectoryStoresAsync"];
        foreach (string operation in operations)
        {
            Mono.Cecil.TypeDefinition state = Assert.Single(facade.NestedTypes,
                type => type.Name.StartsWith("<" + operation + ">d__", StringComparison.Ordinal));
            Mono.Cecil.MethodDefinition body = Assert.Single(state.Methods, method => method.Name == "MoveNext");
            Assert.Contains(body.Body.Instructions.Select(instruction => instruction.Operand).OfType<Mono.Cecil.MethodReference>(),
                call => call.DeclaringType.Name == "ICustomerCaller" && call.Name is "get_Subject" or "HasPermission");
        }
    }

    [Fact]
    public void CustomerApi_uses_application_ports_and_has_a_single_implementation()
    {
        Type[] contracts = [typeof(ICustomerDirectoryApi), typeof(ICustomerStoreAccessApi),
            typeof(ICustomerCheckoutApi), typeof(ICustomersImportApi)];
        Type facade = Assert.Single(ApplicationAssembly.GetTypes(), typeof(ICustomerDirectoryApi).IsAssignableFrom);
        Assert.Equal("OrderPro.Modules.Customers.Application.PublicApi", facade.Namespace);
        foreach (Type contract in contracts)
        {
            Assert.Same(facade, Assert.Single(ApplicationAssembly.GetTypes(), contract.IsAssignableFrom));
            Assert.DoesNotContain(InfrastructureAssembly.GetTypes(), contract.IsAssignableFrom);
        }

        Types.InAssembly(ApplicationAssembly)
            .That().HaveName("CustomerApi")
            .Should().NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore", "Dapper", "System.Data.Common", "Microsoft.Extensions.Configuration",
                "OrderPro.Modules.Customers.Application.Customers.Queries.Access.IAccessQueryRepository",
                "OrderPro.Modules.Customers.Domain.Aggregates")
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveDependencyOn_ApplicationLayer()
    {
        Types.InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOn(ApplicationAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types
            .InAssembly(DomainAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types.InAssembly(ApplicationAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveDependencyOn_PresentationLayer()
    {
        Types.InAssembly(ApplicationAssembly)
            .Should()
            .NotHaveDependencyOn(PresentationAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void PresentationLayer_ShouldNotHaveDependencyOn_InfrastructureLayer()
    {
        Types.InAssembly(PresentationAssembly)
            .Should()
            .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
            .GetResult()
            .ShouldBeSuccessful();
    }
}
