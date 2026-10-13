namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

public interface IRuntimeSettingsClient
{
    Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default);
}
