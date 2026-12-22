using Microsoft.Extensions.Configuration.Json;

namespace OrderPro.Api.Extensions;

internal static class ConfigurationExtensions
{
    internal static void AddModuleConfiguration(this ConfigurationManager configurationBuilder, string[] modules, IHostEnvironment environment)
    {
        foreach (string module in modules)
        {
            configurationBuilder.AddJsonFile($"modules.{module}.json", false, true);

            configurationBuilder.AddJsonFile($"modules.{module}.{environment.EnvironmentName}.json", optional: true, reloadOnChange: true);
        }

        foreach (JsonConfigurationProvider provider in ((IConfigurationRoot)configurationBuilder).Providers.OfType<JsonConfigurationProvider>()
            .Where(provider => provider.Source.Path?.StartsWith("modules.", StringComparison.OrdinalIgnoreCase) is true))
        {
            if (provider.TryGet("ConnectionStrings", out _) || provider.GetChildKeys([], "ConnectionStrings").Any())
            {
                throw new InvalidOperationException($"Connection strings must be configured outside {provider.Source.Path}.");
            }
        }
    }
}
