using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;

namespace OrderPro.Modules.Inventory.Infrastructure.Http;

internal sealed class RuntimeSettingsClient(HttpClient httpClient) : IRuntimeSettingsClient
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

            return raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1";
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
