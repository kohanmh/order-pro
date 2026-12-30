using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Inventory.ArchitectureTests.Domain;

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
    public void Entities_explicitly_use_generic_shared_identity_and_command_ports()
    {
        Type[] entities = [.. GetEntityTypes()];
        Assert.Equal(13, entities.Length);
        Assert.All(entities, type => Assert.True(type.BaseType == typeof(AggregateRoot<Guid>) || type.BaseType == typeof(Entity<Guid>)));
        Type[] contracts = [.. DomainAssembly.GetTypes().Where(type => type.IsInterface && type.Name.EndsWith("CommandRepository", StringComparison.Ordinal))];
        Assert.Equal(10, contracts.Length);
        Assert.All(contracts, contract => Assert.Contains(contract.GetInterfaces(), type => type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>)));
    }

    private static IEnumerable<Type> GetEntityTypes() => DomainAssembly.GetTypes().Where(type => !type.IsAbstract && typeof(Entity<Guid>).IsAssignableFrom(type));
}