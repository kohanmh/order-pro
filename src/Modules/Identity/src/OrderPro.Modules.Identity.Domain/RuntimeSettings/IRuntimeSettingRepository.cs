namespace OrderPro.Modules.Identity.Domain.RuntimeSettings;

public interface IRuntimeSettingRepository
{
    Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken);
    void Add(RuntimeSetting setting);
    void Remove(RuntimeSetting setting);
}
