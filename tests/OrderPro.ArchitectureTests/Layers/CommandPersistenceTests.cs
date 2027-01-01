using System.Reflection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class CommandPersistenceTests
{
    [Theory]
    [InlineData(typeof(IGenericCommandRepository<,>))]
    [InlineData(typeof(GenericCommandRepository<,,>))]
    public void Repository_public_surface_is_limited_to_entity_operations(Type repository)
    {
        Type entityConstraint = Assert.Single(repository.GetGenericArguments()[0].GetGenericParameterConstraints());
        Assert.Equal(typeof(Entity<>), entityConstraint.GetGenericTypeDefinition());
        Assert.Equal(
            ["Add", "Delete", "ExistsAsync", "GetByIdAsync"],
            PublicMethods(repository));
        Assert.Empty(repository.GetFields(BindingFlags.Instance | BindingFlags.Public));
    }

    [Theory]
    [InlineData(typeof(ICommandUnitOfWork))]
    [InlineData(typeof(EfUnitOfWork<>))]
    public void Unit_of_work_public_surface_only_saves_changes(Type unitOfWork)
    {
        Assert.Equal(["SaveChangesAsync"], PublicMethods(unitOfWork));
        Assert.DoesNotContain(
            unitOfWork.Assembly.GetReferencedAssemblies(),
            reference => unitOfWork == typeof(ICommandUnitOfWork)
                && reference.Name!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Non_generic_domain_aliases_are_removed()
    {
        Assembly assembly = typeof(Entity<>).Assembly;
        Assert.Null(assembly.GetType("OrderPro.BuildingBlocks.Domain.Entity"));
        Assert.Null(assembly.GetType("OrderPro.BuildingBlocks.Domain.AggregateRoot"));
    }

    private static string[] PublicMethods(Type type) =>
        type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public)
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
