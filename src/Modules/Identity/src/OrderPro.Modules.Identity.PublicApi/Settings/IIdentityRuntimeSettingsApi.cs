using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public interface IIdentityRuntimeSettingsApi
{
    /// <summary>
    /// Reads a boolean runtime setting. Missing/invalid values return <paramref name="fallback"/>.
    /// </summary>
    Task<bool> GetBoolRuntimeSettingAsync(
        string key,
        bool fallback,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(fallback);

    /// <summary>
    /// Reads an integer runtime setting. Missing/invalid values return <paramref name="fallback"/>.
    /// </summary>
    Task<int> GetIntRuntimeSettingAsync(
        string key,
        int fallback,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(fallback);

    /// <summary>
    /// Reads a string runtime setting. Missing/blank values return <paramref name="fallback"/>.
    /// </summary>
    Task<string> GetStringRuntimeSettingAsync(
        string key,
        string fallback,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(fallback);


}
