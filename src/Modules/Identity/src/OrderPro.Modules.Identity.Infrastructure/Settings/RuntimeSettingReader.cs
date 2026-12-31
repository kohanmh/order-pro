using OrderPro.Modules.Identity.Application.Settings.Queries;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Settings;

namespace OrderPro.Modules.Identity.Infrastructure.Settings;

internal sealed class RuntimeSettingReader(
    IRuntimeSettingQueryRepository settings,
    IEnvironmentRuntimeValues environment,
    ICacheService cache,
    ILogger<RuntimeSettingReader> logger) : IRuntimeSettingReader
{
    internal const string CacheKey = "identity:runtime-settings:v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyList<RuntimeSettingSnapshot>> DescribeAllAsync(CancellationToken cancellationToken = default)
    {
        OverrideSet overrides = await LoadOverridesAsync(cancellationToken);
        List<RuntimeSettingSnapshot> rows = [];
        foreach (RuntimeSettingDefinition definition in RuntimeSettingCatalog.All)
        {
            if (RuntimeSettingCatalog.IsCredential(definition.Key) || RuntimeSettingCatalog.IsBootOnly(definition.Key))
            {
                continue;
            }

            object? envDefault = ParseOrNull(definition.Key, environment.GetRaw(definition.Key));
            bool overridden = overrides.Values.ContainsKey(definition.Key);
            object? effective = overridden ? overrides.Values[definition.Key] : envDefault;
            overrides.Meta.TryGetValue(definition.Key, out RuntimeSettingReadRow? row);
            rows.Add(new RuntimeSettingSnapshot(
                definition.Key,
                definition.Group,
                definition.Help,
                definition.Kind,
                RuntimeSettingCatalog.Accepts(definition),
                definition.Minimum,
                envDefault,
                effective,
                overridden,
                row?.UpdatedBy,
                row?.UpdatedAtUtc));
        }

        return rows;
    }

    public async Task<T> GetAsync<T>(string key, T fallback, CancellationToken cancellationToken = default)
    {
        try
        {
            OverrideSet overrides = await LoadOverridesAsync(cancellationToken);
            if (overrides.Values.TryGetValue(key, out object? parsed) && parsed is T typed)
            {
                return typed;
            }

            object? env = ParseOrNull(key, environment.GetRaw(key));
            if (env is T envTyped)
            {
                return envTyped;
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Runtime setting {Key} fell back to environment default", key);
        }

        return fallback;
    }

    public async Task InvalidateAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.RemoveAsync(CacheKey, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not invalidate runtime settings cache");
        }
    }

    private async Task<OverrideSet> LoadOverridesAsync(CancellationToken cancellationToken)
    {
        try
        {
            Dictionary<string, string>? cached = await cache.GetAsync<Dictionary<string, string>>(CacheKey, cancellationToken);
            if (cached is not null)
            {
                var parsedCache = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach ((string key, string raw) in cached)
                {
                    if (RuntimeSettingCatalog.TryParse(key, raw, out object? value) && value is not null)
                    {
                        parsedCache[key] = value;
                    }
                }

                return new OverrideSet(parsedCache, new Dictionary<string, RuntimeSettingReadRow>(StringComparer.Ordinal));
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Runtime settings cache unreadable; using environment");
            return OverrideSet.Empty;
        }

        IReadOnlyList<RuntimeSettingReadRow> rows;
        try
        {
            rows = await settings.ListAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Runtime settings table unreadable; using environment");
            return OverrideSet.Empty;
        }

        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        var meta = new Dictionary<string, RuntimeSettingReadRow>(StringComparer.Ordinal);
        foreach (RuntimeSettingReadRow row in rows)
        {
            if (!RuntimeSettingCatalog.TryParse(row.Key, row.Value, out object? parsed) || parsed is null)
            {
                continue;
            }

            values[row.Key] = parsed;
            stored[row.Key] = row.Value;
            meta[row.Key] = row;
        }

        try
        {
            await cache.SetAsync(CacheKey, stored, CacheTtl, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Runtime settings cache unwritable; not memoizing");
        }

        return new OverrideSet(values, meta);
    }

    private static object? ParseOrNull(string key, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return RuntimeSettingCatalog.TryParse(key, raw, out object? parsed) ? parsed : null;
    }

    private sealed record OverrideSet(
        IReadOnlyDictionary<string, object> Values,
        IReadOnlyDictionary<string, RuntimeSettingReadRow> Meta)
    {
        public static OverrideSet Empty { get; } = new(
            new Dictionary<string, object>(StringComparer.Ordinal),
            new Dictionary<string, RuntimeSettingReadRow>(StringComparer.Ordinal));
    }
}
