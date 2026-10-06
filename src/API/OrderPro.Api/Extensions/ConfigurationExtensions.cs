namespace OrderPro.Api.Extensions;

internal static class ConfigurationExtensions
{
    internal static void AddModuleConfiguration(this IConfigurationBuilder configurationBuilder, string[] modules, IHostEnvironment environment)
    {
        bool isLocal = environment.IsEnvironment("Local");
        foreach (string module in modules)
        {
            configurationBuilder.AddJsonFile($"modules.{module}.json", false, true);
            if (isLocal)
            {
                configurationBuilder.AddJsonFile($"modules.{module}.{environment.EnvironmentName}.json", optional: true, reloadOnChange: true);
            }
        }
    }
}