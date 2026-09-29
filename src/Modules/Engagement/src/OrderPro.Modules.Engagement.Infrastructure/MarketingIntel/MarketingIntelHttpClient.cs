using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Domain;

namespace OrderPro.Modules.Engagement.Infrastructure.MarketingIntel;

internal sealed class MarketingIntelHttpClient(HttpClient httpClient) : IMarketingIntelAudience
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(
        Guid segmentId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (httpClient.BaseAddress is null)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/marketing-intel/segments/{segmentId:D}/members");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.CustomersUnavailable);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
            }

            if (!response.IsSuccessStatusCode)
            {
                return Result.Success<IReadOnlyList<Guid>>([]);
            }

            MembersBody? body = await response.Content.ReadFromJsonAsync<MembersBody>(Json, cancellationToken);
            return Result.Success<IReadOnlyList<Guid>>(body?.UserIds ?? []);
        }
    }

    private sealed record MembersBody(Guid[]? UserIds);
}
