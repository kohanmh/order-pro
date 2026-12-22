using Microsoft.Extensions.Configuration.Json;

namespace OrderPro.Api.Extensions;

internal static class ConfigurationExtensions
{
    internal static void AddModuleConfiguration(this ConfigurationManager configurationBuilder, string[] modules, IHostEnvironment environment)
    {
        foreach (string module in modules)
        {
            configurationBuilder.AddModuleJson(module, $"modules.{module}.json", optional: false);
            configurationBuilder.AddModuleJson(module, $"modules.{module}.{environment.EnvironmentName}.json", optional: true);
        }
    }

    internal static IConfiguration ForModule(this IConfiguration configuration, string module) =>
        new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddConfiguration(configuration.GetSection($"ModuleConnectionOverrides:{module}"))
            .Build();

    private static void AddModuleJson(this IConfigurationBuilder builder, string module, string path, bool optional)
    {
        var source = new ModuleJsonSource(module) { Path = path, Optional = optional, ReloadOnChange = true };
        builder.Add(source);
    }

    private sealed class ModuleJsonSource(string module) : JsonConfigurationSource
    {
        public override IConfigurationProvider Build(IConfigurationBuilder builder)
        {
            EnsureDefaults(builder);
            return new ModuleJsonProvider(this, module);
        }
    }

    private sealed class ModuleJsonProvider(JsonConfigurationSource source, string module) : JsonConfigurationProvider(source)
    {
        public override void Load(Stream stream)
        {
            base.Load(stream);
            string[] keys = [.. Data.Keys.Where(key => key.Equals("ConnectionStrings", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("ConnectionStrings:", StringComparison.OrdinalIgnoreCase))];
            foreach (string key in keys)
            {
                string? value = Data[key];
                Data.Remove(key);
                Data[$"ModuleConnectionOverrides:{module}:{key}"] = value;
            }
        }
    }
}
