namespace OrderPro.Modules.Assistant.Application.Abstractions.Identity;

public interface IRuntimeSettingsClient
{
    Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken cancellationToken = default);

    Task<int> GetIntAsync(string key, int fallback, CancellationToken cancellationToken = default);

    Task<string> GetStringAsync(string key, string fallback, CancellationToken cancellationToken = default);
}
