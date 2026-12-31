using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public interface IIdentityUserDirectoryApi
{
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

    Task<IdentityUserDetails?> GetUserDetailsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IdentityUserDetails?>(null);
}
