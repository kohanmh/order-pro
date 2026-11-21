namespace OrderPro.Modules.Identity.Domain.Settings;

public interface IRuntimeSettingRepository
{
    Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken);
    void Add(RuntimeSetting setting);
    void Remove(RuntimeSetting setting);
}
