using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityProductCategoryGrant(
    bool Restricted,
    IReadOnlyList<Guid> CategoryIds);

public interface IIdentityCategoryGrantApi
{
    /// <summary>Resolves the category grant for a user selected by a trusted module caller.</summary>
    Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default);


}
