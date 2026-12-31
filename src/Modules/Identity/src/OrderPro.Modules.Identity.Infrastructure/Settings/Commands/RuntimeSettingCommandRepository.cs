using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Settings;

internal sealed class RuntimeSettingCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<RuntimeSetting, Guid, IdentityDbContext>(session), IRuntimeSettingCommandRepository
{
    public Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        FirstRelatedAsync<RuntimeSetting>(item => item.Key == key, cancellationToken);

    public async Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken) =>
        await LoadOrderedAsync(item => item.Key, cancellationToken);


}
