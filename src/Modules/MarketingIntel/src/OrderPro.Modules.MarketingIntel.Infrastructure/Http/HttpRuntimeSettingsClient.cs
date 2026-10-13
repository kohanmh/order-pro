using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpRuntimeSettingsClient(HttpClient http) : IRuntimeSettingsClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await http.PostAsJsonAsync(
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
}
