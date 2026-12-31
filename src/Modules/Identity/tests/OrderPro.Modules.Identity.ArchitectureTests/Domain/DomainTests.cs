using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Identity.ArchitectureTests.Domain;

public class DomainTests : BaseTest
{
    [Fact]
    public void DomainEvents_Should_BeSealed()
    {
        Types.InAssembly(DomainAssembly)
            .That()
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
            .Inherit(typeof(DomainEvent))
            .Should()
            .HaveNameEndingWith("DomainEvent")
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void Entities_ShouldHave_PrivateParameterlessConstructor()
    {
        IEnumerable<Type> entityTypes = GenericEntities().Where(type => type.Name != "Permission");

        var failingTypes = new List<Type>();
        foreach (Type entityType in entityTypes)
        {
            ConstructorInfo[] constructors = entityType.GetConstructors(BindingFlags.NonPublic |
                                                                        BindingFlags.Instance);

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
        IEnumerable<Type> entityTypes = GenericEntities().Where(type => type.Name != "Permission");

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
    public void Existing_single_id_entities_use_explicit_shared_generic_base_types()
    {
        var expected = new Dictionary<string, Type>
        {
            ["User"] = typeof(AggregateRoot<Guid>),
            ["Device"] = typeof(AggregateRoot<Guid>),
            ["DeviceAccessControl"] = typeof(AggregateRoot<Guid>),
            ["DevicePushToken"] = typeof(Entity<Guid>),
            ["OtpCode"] = typeof(AggregateRoot<Guid>),
            ["OtpSend"] = typeof(Entity<Guid>),
            ["OtpVerifyAttempt"] = typeof(Entity<Guid>),
            ["PushSubscription"] = typeof(AggregateRoot<Guid>),
            ["RuntimeSetting"] = typeof(AggregateRoot<Guid>),
            ["Session"] = typeof(Entity<Guid>),
            ["Role"] = typeof(AggregateRoot<int>),
            ["Permission"] = typeof(Entity<int>)
        };
        Type[] entities = [.. GenericEntities()];
        Assert.Equal(expected.Count, entities.Length);
        foreach (Type entity in entities)
        {
            Assert.Equal(expected[entity.Name], entity.BaseType);
            Assert.Null(entity.GetProperty("Id", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public));
        }
    }

    // Permission retains its existing public constructor used by seed/role callers.
    private static IEnumerable<Type> GenericEntities() => DomainAssembly.GetTypes()
        .Where(type => type.IsClass && !type.IsAbstract && IsGenericEntity(type));

    private static bool IsGenericEntity(Type type)
    {
        for (Type? current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>))
            {
                return true;
            }
        }
        return false;
    }
}
