using System.Reflection;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

public static class ModuleBootstrapperDiscovery
{
    public const string ManifestKey = "OrderPro.ModuleBootstrapper";

    // The host build emits the manifest from its explicit Bootstrapper project references.
    // Do not probe a directory or load unrelated assemblies that happen to be present.
    public static IModuleBootstrapper[] FromHost(Assembly hostAssembly)
    {
        string[] names = [.. hostAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Where(attribute => attribute.Key == ManifestKey)
            .Select(attribute => attribute.Value ?? throw new InvalidOperationException("Empty module manifest entry."))];
        if (names.Length == 0 || names.Distinct(StringComparer.Ordinal).Count() != names.Length
            || names.Any(name => !name.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
                || !name.EndsWith(".Bootstrapper", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("Invalid or empty module bootstrapper manifest.");
        }

        return FromAssemblies(names.Select(name => Assembly.Load(new AssemblyName(name))));
    }

    public static IModuleBootstrapper[] FromAssemblies(IEnumerable<Assembly> assemblies)
    {
        List<IModuleBootstrapper> modules = [];
        foreach (Assembly assembly in assemblies.Distinct())
        {
            Type[] candidates = [.. assembly.DefinedTypes.Where(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && typeof(IModuleBootstrapper).IsAssignableFrom(type))];
            if (candidates is not [Type candidate] || candidate.GetConstructor(Type.EmptyTypes) is null)
            {
                throw new InvalidOperationException($"Assembly {assembly.GetName().Name} must contain exactly one module bootstrapper with a public parameterless constructor.");
            }

            var module = (IModuleBootstrapper)Activator.CreateInstance(candidate)!;
            if (string.IsNullOrWhiteSpace(module.Name) || module.Name.Any(c => !char.IsAsciiLetterOrDigit(c))
                || assembly.GetName().Name is not string bootstrapperName
                || !string.Equals(bootstrapperName, $"OrderPro.Modules.{module.Name}.Bootstrapper", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(bootstrapperName, module.ApplicationAssembly.GetName().Name!.Replace(".Application", ".Bootstrapper", StringComparison.Ordinal), StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Invalid metadata for bootstrapper {candidate.Name}.");
            }

            modules.Add(module);
        }

        if (modules.Count == 0 || modules.Select(module => module.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != modules.Count
            || modules.Select(module => module.ApplicationAssembly).Distinct().Count() != modules.Count)
        {
            throw new InvalidOperationException("Module bootstrapper names and application assemblies must be unique.");
        }

        return [.. modules.OrderBy(module => module.Order).ThenBy(module => module.Name, StringComparer.Ordinal)];
    }
}