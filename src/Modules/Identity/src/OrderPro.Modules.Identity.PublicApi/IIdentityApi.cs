using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityProductCategoryGrant(
    bool Restricted,
    IReadOnlyList<Guid> CategoryIds);

public interface IIdentityApi
{
    /// <summary>Resolves the category grant for a user selected by a trusted module caller.</summary>
    Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// In-process user directory lookup (same contract as HTTP POST /users/by-ids).
    /// Failures return an empty map so callers can soft-fail display fields.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IdentityUserLookup>> GetUsersByIdsAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IdentityUserLookup>>(
            new Dictionary<Guid, IdentityUserLookup>());

    Task<IReadOnlyList<Guid>> SearchUserIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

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

    Task<Result<IdentityPostalCodeInquiryResult>> InquirePostalCodeAsync(
        string postalCode,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IdentityPostalCodeInquiryResult>(
            Error.Problem("PostalInquiry.NotSupported", "Postal code inquiry is not available in this host.")));
}
