using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Settings;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Settings;

internal sealed class RuntimeSettingRepository(IdentityDbContext context) : IRuntimeSettingRepository
{
    public Task<RuntimeSetting?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        context.RuntimeSettings.FirstOrDefaultAsync(item => item.Key == key, cancellationToken);

    public async Task<IReadOnlyList<RuntimeSetting>> ListAsync(CancellationToken cancellationToken) =>
        await context.RuntimeSettings.OrderBy(item => item.Key).ToListAsync(cancellationToken);

    public void Add(RuntimeSetting setting) => context.RuntimeSettings.Add(setting);

    public void Remove(RuntimeSetting setting) => context.RuntimeSettings.Remove(setting);

    public void AddAudit(RuntimeSettingAudit audit) => context.RuntimeSettingAudits.Add(audit);
}
