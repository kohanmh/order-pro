using System.Reflection;
using System.Runtime.Loader;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

internal sealed record ModuleMessagingAssemblies(Assembly Application, Assembly? Presentation, Assembly? IntegrationContracts)
{
    internal Assembly[] HandlerAssemblies => Presentation is null ? [Application] : [Application, Presentation];
}

internal static class ModuleAssemblyDiscovery
{
    private const string ManifestKey = "OrderPro.ModuleProject";

    internal static ModuleMessagingAssemblies ForMessaging(Type context, Type unitOfWorkContract)
    {
        const string infrastructureSuffix = ".Infrastructure";
        string infrastructureName = context.Assembly.GetName().Name!;
        if (!infrastructureName.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
            || !infrastructureName.EndsWith(infrastructureSuffix, StringComparison.Ordinal)
            || !unitOfWorkContract.IsInterface || unitOfWorkContract == typeof(ICommandUnitOfWork)
            || !unitOfWorkContract.IsAssignableTo(typeof(ICommandUnitOfWork)))
        {
            throw new InvalidOperationException("Integration discovery requires a module-owned context and UnitOfWork contract.");
        }

        string owner = infrastructureName[..^infrastructureSuffix.Length];
        Assembly application = unitOfWorkContract.Assembly;
        if (application.GetName().Name != owner + ".Application")
        {
            throw new InvalidOperationException("Integration discovery must use the owning module's Application contract.");
        }

        // Its bootstrapper is already loaded by composition; validate its type instead of scanning arbitrary DLLs.
        AssemblyLoadContext loadContext = AssemblyLoadContext.GetLoadContext(context.Assembly)!;
        Assembly bootstrapper = loadContext.Assemblies.SingleOrDefault(assembly =>
            assembly.GetName().Name == owner + ".Bootstrapper")
            ?? throw new InvalidOperationException($"The bootstrapper for {owner} must be loaded before messaging composition.");
        if (bootstrapper.DefinedTypes.Count(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && typeof(IModuleBootstrapper).IsAssignableFrom(type)) != 1)
        {
            throw new InvalidOperationException($"Invalid bootstrapper for {owner}.");
        }

        HashSet<string> declared = ProjectNames(bootstrapper, context.Assembly, application);
        if (!declared.Contains(owner + ".Application") || !declared.Contains(owner + ".Infrastructure"))
        {
            throw new InvalidOperationException($"The module project manifest for {owner} is incomplete.");
        }

        Assembly? presentation = LoadDeclared(owner + ".Presentation");
        if (presentation is not null)
        {
            declared.UnionWith(ProjectNames(presentation));
        }

        return new ModuleMessagingAssemblies(application, presentation, LoadDeclared(owner + ".IntegrationEvents"));

        // Only a declared, exact owner-and-role assembly can be loaded. Missing declared assemblies fail startup.
        Assembly? LoadDeclared(string name) => declared.Contains(name)
            ? loadContext.LoadFromAssemblyName(new AssemblyName(name))
            : null;
    }

    private static HashSet<string> ProjectNames(params Assembly[] assemblies) =>
        assemblies.SelectMany(assembly => assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            .Where(attribute => attribute.Key == ManifestKey)
            .Select(attribute => attribute.Value ?? throw new InvalidOperationException("Empty module project manifest entry."))
            .ToHashSet(StringComparer.Ordinal);
}
