namespace OrderPro.Modules.Identity.Application.Abstractions.Settings;

public interface IRuntimeSettingReader
{
    Task<IReadOnlyList<RuntimeSettingSnapshot>> DescribeAllAsync(CancellationToken cancellationToken = default);

    Task<T> GetAsync<T>(string key, T fallback, CancellationToken cancellationToken = default);

    Task InvalidateAsync(CancellationToken cancellationToken = default);
}

public sealed record RuntimeSettingSnapshot(
    string Key,
    string Group,
    string Help,
    string Kind,
    string Accepts,
    int? Minimum,
    object? Default,
    object? Effective,
    bool Overridden,
    Guid? UpdatedBy,
    DateTime? UpdatedAtUtc);
