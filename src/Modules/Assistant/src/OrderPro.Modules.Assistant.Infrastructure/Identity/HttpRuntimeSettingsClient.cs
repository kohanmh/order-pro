using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Identity;

namespace OrderPro.Modules.Assistant.Infrastructure.Identity;

internal sealed class HttpRuntimeSettingsClient(HttpClient httpClient) : IRuntimeSettingsClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/identity/runtime-settings/values",
                new { keys = new[] { key } },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return fallback;
            }

            Dictionary<string, string>? map =
                await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(Json, cancellationToken);
            if (map is null || !map.TryGetValue(key, out string? raw))
            {
                return fallback;
            }

            if (raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1")
            {
                return true;
            }

            if (raw.Equals("false", StringComparison.OrdinalIgnoreCase) || raw == "0")
            {
                return false;
            }

            return fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/identity/runtime-settings/values",
                new { keys = new[] { key } },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return fallback;
            }

            Dictionary<string, string>? map =
                await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(Json, cancellationToken);
            if (map is null || !map.TryGetValue(key, out string? raw))
            {
                return fallback;
            }

            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                ? number
                : fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    public async Task<string> GetStringAsync(string key, string fallback, CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(
                "v1/identity/runtime-settings/values",
                new { keys = new[] { key } },
                Json,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return fallback;
            }

            Dictionary<string, string>? map =
                await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(Json, cancellationToken);
            if (map is null || !map.TryGetValue(key, out string? raw) || string.IsNullOrWhiteSpace(raw))
            {
                return fallback;
            }

            return raw.Trim();
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
