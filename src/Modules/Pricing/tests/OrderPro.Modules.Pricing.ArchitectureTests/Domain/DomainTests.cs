using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Pricing.ArchitectureTests.Domain;

public class DomainTests : BaseTest
{
    [Fact]
    public void DomainEvents_Should_BeSealed()
    {
        Types.InAssembly(DomainAssembly)
            .That()
            .ImplementInterface(typeof(IDomainEvent))
            .Or()
            .Inherit(typeof(DomainEvent))
            .Should()
            .BeSealed()
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void DomainEvent_ShouldHave_DomainEventPostfix()
    {
        Types.InAssembly(DomainAssembly)
            .That()
            .ImplementInterface(typeof(IDomainEvent))
            .Or()
            .Inherit(typeof(DomainEvent))
            .Should()
            .HaveNameEndingWith("DomainEvent")
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void Entities_ShouldHave_PrivateParameterlessConstructor()
    {
        IEnumerable<Type> entityTypes = GetEntityTypes();

        var failingTypes = new List<Type>();
        foreach (Type entityType in entityTypes)
        {
            ConstructorInfo[] constructors = entityType.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance);

            if (!constructors.Any(c => c.IsPrivate && c.GetParameters().Length == 0))
            {
                failingTypes.Add(entityType);
            }
        }

        failingTypes.Should().BeEmpty();
    }

    [Fact]
    public void Entities_ShouldOnlyHave_PrivateConstructors()
    {
        IEnumerable<Type> entityTypes = GetEntityTypes();

        var failingTypes = new List<Type>();
        foreach (Type entityType in entityTypes)
        {
            ConstructorInfo[] constructors = entityType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

            if (constructors.Any())
            {
                failingTypes.Add(entityType);
            }
        }

        failingTypes.Should().BeEmpty();
    }

    [Fact]
    public void Entities_use_the_explicit_generic_building_blocks_bases()
    {
        Type[] entities = [.. GetEntityTypes()];
        Assert.Equal(6, entities.Length);
        Assert.Equal(5, entities.Count(type => type.BaseType == typeof(AggregateRoot<Guid>)));
        Assert.Single(entities, type => type.BaseType == typeof(Entity<Guid>));
        Assert.All(entities, type => Assert.True(type.IsSealed));
        Assert.All(entities, type => Assert.True(type.BaseType == typeof(AggregateRoot<Guid>) || type.BaseType == typeof(Entity<Guid>)));
    }

    [Fact]
    public void Command_repository_ports_inherit_the_matching_generic_contract()
    {
        Type[] contracts = [.. DomainAssembly.GetTypes().Where(type => type.IsInterface && type.Name.EndsWith("CommandRepository", StringComparison.Ordinal))];
        Assert.Equal(5, contracts.Length);
        foreach (Type contract in contracts)
        {
            Type generic = Assert.Single(contract.GetInterfaces(), type => type.IsGenericType
                && type.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type aggregate = generic.GetGenericArguments()[0];
            Assert.Equal(typeof(Guid), generic.GetGenericArguments()[1]);
            Assert.Equal(typeof(AggregateRoot<Guid>), aggregate.BaseType);
            Assert.Equal($"I{aggregate.Name}CommandRepository", contract.Name);
            Assert.DoesNotContain(contract.GetMethods(), method => method.Name is "GetAsync" or "Insert");
        }
    }

    [Fact]
    public void Domain_files_follow_business_concepts_and_complex_aggregate_folders()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string domain = Path.Combine(root.FullName, "src", "Modules", "Pricing", "src", "OrderPro.Modules.Pricing.Domain");
        foreach ((string concept, string aggregate) in new[] { ("Vendors", "Vendor"), ("VendorBranches", "VendorBranch"), ("VendorProducts", "VendorProduct") })
        {
            string folder = Path.Combine(domain, concept, "Aggregate");
            foreach (string file in new[] { $"{aggregate}.cs", $"{aggregate}Errors.cs", $"I{aggregate}CommandRepository.cs" })
            {
                Assert.True(File.Exists(Path.Combine(folder, file)), $"Missing {concept}/Aggregate/{file}");
            }
        }
    }

    private static IEnumerable<Type> GetEntityTypes() => DomainAssembly.GetTypes().Where(type =>
        !type.IsAbstract && typeof(Entity<Guid>).IsAssignableFrom(type));
}