using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using Quartz;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

public static class ModuleQuartzRegistration
{
    /// <summary>Discover the owning module's existing Quartz configuration contracts, not job names or unrelated options.</summary>
    public static IServiceCollection AddModuleQuartzJobs<TDbContext>(this IServiceCollection services)
        where TDbContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        Assembly assembly = typeof(TDbContext).Assembly;
        string name = assembly.GetName().Name!;
        if (!name.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
            || !name.EndsWith(".Infrastructure", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Quartz job discovery requires the owning module Infrastructure assembly.");
        }

        foreach (TypeInfo implementation in assembly.DefinedTypes
                     .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                         && typeof(IConfigureOptions<QuartzOptions>).IsAssignableFrom(type))
                     .OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            // ConfigureOptions<T> registers option configurators as transient. Keep the exact contract and lifetime.
            services.AddOptions();
            services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IConfigureOptions<QuartzOptions>), implementation));
        }

        return services;
    }
}
