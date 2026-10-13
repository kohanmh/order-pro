using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class MarketingGateClient(HttpClient httpClient) : IMarketingGateClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record KillSwitchDto(string Scope, bool IsBlocked);
    private sealed record ConsentDto(Guid? UserId, string Channel, string Decision);

    public async Task<bool> CanSendVisitSmsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || httpClient.BaseAddress is null)
        {
            return false;
        }

        try
        {
            IReadOnlyList<KillSwitchDto>? switches = await httpClient.GetFromJsonAsync<IReadOnlyList<KillSwitchDto>>(
                "v1/marketing-intel/kill-switch",
                Json,
                cancellationToken);
            if (switches is not null
                && switches.Any(item => item.IsBlocked && IsSmsScope(item.Scope)))
            {
                return false;
            }

            IReadOnlyList<ConsentDto>? consents = await httpClient.GetFromJsonAsync<IReadOnlyList<ConsentDto>>(
                "v1/marketing-intel/consents?take=200",
                Json,
                cancellationToken);
            if (consents is null || consents.Count == 0)
            {
                return false;
            }

            return consents.Any(item =>
                item.UserId == userId
                && string.Equals(item.Channel, "sms", StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Decision, "granted", StringComparison.OrdinalIgnoreCase));
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static bool IsSmsScope(string? scope) =>
        string.Equals(scope, "Sms", StringComparison.OrdinalIgnoreCase)
        || string.Equals(scope, "All", StringComparison.OrdinalIgnoreCase);
}
