using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Engagement.ArchitectureTests.Domain;

public class DomainTests : BaseTest
{
    [Fact]
    public void Domain_entities_use_explicit_shared_Generic_identity()
    {
        Type[] entities = [.. DomainAssembly.GetTypes().Where(type => typeof(Entity<Guid>).IsAssignableFrom(type))];
        Assert.Equal(22, entities.Length);
        Assert.All(entities, type =>
        {
            Assert.True(type.BaseType == typeof(Entity<Guid>) || type.BaseType == typeof(AggregateRoot<Guid>), type.FullName);
            Assert.Null(type.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));
        });
    }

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
        IEnumerable<Type> entityTypes = DomainAssembly.GetTypes().Where(type => typeof(Entity<Guid>).IsAssignableFrom(type));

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
        IEnumerable<Type> entityTypes = DomainAssembly.GetTypes().Where(type => typeof(Entity<Guid>).IsAssignableFrom(type));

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
}
