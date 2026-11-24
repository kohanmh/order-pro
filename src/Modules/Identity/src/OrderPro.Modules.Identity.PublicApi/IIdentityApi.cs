namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityProductCategoryGrant(
    bool Restricted,
    IReadOnlyList<Guid> CategoryIds);

public interface IIdentityApi
{
    Task<IdentityProductCategoryGrant> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
