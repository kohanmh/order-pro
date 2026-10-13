namespace OrderPro.Modules.Inventory.Application.Abstractions.Identity;

public interface IRuntimeSettingsClient
{
    Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken cancellationToken = default);
}
