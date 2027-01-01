using System.Reflection;
using System.Runtime.CompilerServices;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

internal sealed record ModulePersistenceTypes(string Module, Type Context, Type Contract, Type UnitOfWork, Type WriteScope, Type ReadScope, Type? Policy);

internal static class ModulePersistenceDiscovery
{
    private static readonly ConditionalWeakTable<Assembly, ModulePersistenceTypes> Cache = new();

    internal static ModulePersistenceTypes FromInfrastructure(Assembly infrastructure)
    {
        ArgumentNullException.ThrowIfNull(infrastructure);
        return Cache.GetValue(infrastructure, Discover);
    }

    private static ModulePersistenceTypes Discover(Assembly infrastructure)
    {
        const string prefix = "OrderPro.Modules.";
        const string suffix = ".Infrastructure";
        string name = infrastructure.GetName().Name!;
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || !name.EndsWith(suffix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Persistence discovery requires the owning module Infrastructure assembly.");
        }

        string owner = name[..^suffix.Length];
        string module = owner[prefix.Length..];
        Type[] implementations = [.. infrastructure.GetTypes().Where(IsConcrete)];
        Type readScope = ExactlyOne(implementations.Where(type => typeof(IModuleReadScope).IsAssignableFrom(type)),
            "IModuleReadScope", module);
        Type context = ExactlyOne(implementations.Where(type => typeof(ModuleDbContext).IsAssignableFrom(type)),
            "ModuleDbContext", module);
        Type unitOfWork = ExactlyOne(implementations.Where(type => typeof(EfUnitOfWork<>).MakeGenericType(context).IsAssignableFrom(type)),
            "EfUnitOfWork for the owning context", module);
        Type contract = ExactlyOne(unitOfWork.GetInterfaces().Where(type => type != typeof(ICommandUnitOfWork)
            && typeof(ICommandUnitOfWork).IsAssignableFrom(type)), "specialized ICommandUnitOfWork", module);
        Assembly application = contract.Assembly;
        if (application.GetName().Name != owner + ".Application")
        {
            throw new InvalidOperationException($"UnitOfWork contract must belong to {owner}.Application.");
        }

        Type[] applicationTypes = [.. application.GetTypes().Where(IsConcrete)];
        Type writeScope = ExactlyOne(applicationTypes.Where(type => typeof(IModuleWriteScope).IsAssignableFrom(type)),
            "IModuleWriteScope", module);
        Type[] policyTypes = [.. applicationTypes.Where(type => type.GetInterfaces().Any(IsPolicy))];
        Type? policy = null;
        if (policyTypes.Length != 0)
        {
            policy = ExactlyOne(policyTypes, "IIdempotencyPolicy", module);
            Type[] policyContracts = [.. policy.GetInterfaces().Where(IsPolicy)];
            if (policyContracts.Length != 1 || policyContracts[0].GenericTypeArguments[0] != writeScope)
            {
                throw new InvalidOperationException($"Idempotency policy for {module} must use the owning write scope.");
            }
        }

        return new ModulePersistenceTypes(module, context, contract, unitOfWork, writeScope, readScope, policy);
    }

    private static bool IsConcrete(Type type) => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters;

    private static bool IsPolicy(Type type) => type.IsGenericType
        && type.GetGenericTypeDefinition() == typeof(IIdempotencyPolicy<>);

    private static Type ExactlyOne(IEnumerable<Type> candidates, string role, string module)
    {
        Type[] types = [.. candidates];
        if (types.Length != 1)
        {
            throw new InvalidOperationException($"Expected exactly one {role} for {module}; found {types.Length}.");
        }

        return types[0];
    }
}
