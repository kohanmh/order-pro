using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;

namespace OrderPro.Modules.DataImport.Infrastructure;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class EtlRegistrationOrderAttribute(int order) : Attribute
{
    public int Order { get; } = order;
}

internal static class EtlRegistration
{
    internal static void AddDiscoveredEtlServices(this IServiceCollection services)
    {
        Type[] readers = Discover<IEtlTableReader>();
        Type[] applicators = Discover<IImportEntityApplicator>();
        foreach (Type reader in readers)
        {
            services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IEtlTableReader), reader));
        }
        foreach (Type applicator in applicators)
        {
            services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IImportEntityApplicator), applicator));
        }
    }

    private static Type[] Discover<TContract>()
    {
        (TypeInfo Type, int Order)[] candidates = typeof(TContract).Assembly.DefinedTypes
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                && typeof(TContract).IsAssignableFrom(type))
            .Select(type => (Type: type, Order: type.GetCustomAttribute<EtlRegistrationOrderAttribute>()?.Order
                ?? throw new InvalidOperationException($"ETL registration order is missing for {type.FullName}.")))
            .ToArray();

        if (candidates.GroupBy(candidate => candidate.Order).Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException($"Duplicate ETL registration order for {typeof(TContract).Name}.");
        }

        return candidates.OrderBy(candidate => candidate.Order).Select(candidate => (Type)candidate.Type).ToArray();
    }
}
