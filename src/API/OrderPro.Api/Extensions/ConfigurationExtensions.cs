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

    internal static IConfiguration ForModuleWithExternalConnectionOverrides(this IConfiguration configuration, string module, IHostEnvironment environment, string[] args)
    {
        using var external = new ConfigurationManager();
        if (environment.IsDevelopment() || environment.IsEnvironment("Local") || environment.IsEnvironment("Local-stage"))
        {
            external.AddUserSecrets<Program>(optional: true);
        }

        external.AddEnvironmentVariables();
        external.AddCommandLine(args);
        IConfigurationSection connections = external.GetSection($"ModuleConnectionOverrides:{module}:ConnectionStrings");
        var overrides = new Dictionary<string, string?>();
        foreach (string name in new[] { "ReadDatabase", "WriteDatabase" })
        {
            if (connections[name] is { } value)
            {
                overrides.Add($"ConnectionStrings:{name}", value);
            }
        }

        return new ConfigurationBuilder()
            .AddConfiguration(configuration.ForModule(module))
            .AddInMemoryCollection(overrides)
            .Build();
    }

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
