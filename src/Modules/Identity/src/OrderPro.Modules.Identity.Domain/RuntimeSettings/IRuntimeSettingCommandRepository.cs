using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.RuntimeSettings;

public interface IRuntimeSettingCommandRepository : IGenericCommandRepository<RuntimeSetting, Guid>
{
    Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken);
}
