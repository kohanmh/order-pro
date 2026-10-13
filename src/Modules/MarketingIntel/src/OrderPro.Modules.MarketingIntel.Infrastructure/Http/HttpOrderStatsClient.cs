using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class HttpOrderStatsClient(HttpClient http, IHttpContextAccessor httpContextAccessor) : IOrderStatsClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyList<IntelOrderStatDto>> ListAsync(int days, CancellationToken cancellationToken) =>
        GetAsync<IntelOrderStatDto>($"v1/ordering/admin/intel-order-stats?days={Math.Clamp(days, 1, 3650)}", cancellationToken);

    public async Task<IReadOnlyList<IntelOrderCountDto>> CountAsync(
        IReadOnlyList<Guid> customerIds,
        int days,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. customerIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return [];
        }

        return await PostAsync<IntelOrderCountDto>(
            "v1/ordering/admin/intel-order-counts",
            new { customerIds = ids, days = Math.Clamp(days, 1, 3650) },
            cancellationToken);
    }

    private async Task<IReadOnlyList<T>> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        if (http.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            ForwardBearer(request);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            return await response.Content.ReadFromJsonAsync<List<T>>(Json, cancellationToken) ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<T>> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        if (http.BaseAddress is null)
        {
            return [];
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = JsonContent.Create(body, options: Json)
            };
            ForwardBearer(request);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            return await response.Content.ReadFromJsonAsync<List<T>>(Json, cancellationToken) ?? [];
        }
        catch (HttpRequestException)
        {
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    private void ForwardBearer(HttpRequestMessage request)
    {
        string? bearer = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(bearer))
        {
            return;
        }

        if (bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = AuthenticationHeaderValue.Parse(bearer);
        }
        else
        {
            request.Headers.TryAddWithoutValidation("Authorization", bearer);
        }
    }
}
