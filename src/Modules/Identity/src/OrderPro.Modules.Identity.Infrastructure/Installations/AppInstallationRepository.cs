using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Installations;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Installations;

internal sealed class AppInstallationRepository(IdentityDbContext context) : IAppInstallationRepository
{
    public Task<AppInstallation?> GetAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default) =>
        context.AppInstallations.FirstOrDefaultAsync(
            installation => installation.UserId == userId && installation.DeviceId == deviceId,
            cancellationToken);

    public void Insert(AppInstallation installation) => context.AppInstallations.Add(installation);

    public async Task<InstallStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        int total = await context.AppInstallations.CountAsync(cancellationToken);
        int active = await context.AppInstallations.CountAsync(installation => installation.IsActive, cancellationToken);
        List<InstallPlatformCount> platforms = await context.AppInstallations
            .GroupBy(installation => installation.Platform)
            .Select(group => new InstallPlatformCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        return new InstallStats(total, active, platforms);
    }
}
