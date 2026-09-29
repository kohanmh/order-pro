namespace OrderPro.Modules.Identity.Domain.Installations;

public interface IAppInstallationRepository
{
    Task<AppInstallation?> GetAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default);
    void Insert(AppInstallation installation);
    Task<InstallStats> GetStatsAsync(CancellationToken cancellationToken = default);
}

public sealed record InstallStats(int TotalInstalls, int ActiveInstalls, IReadOnlyList<InstallPlatformCount> Platforms);

public sealed record InstallPlatformCount(string Platform, int Count);
