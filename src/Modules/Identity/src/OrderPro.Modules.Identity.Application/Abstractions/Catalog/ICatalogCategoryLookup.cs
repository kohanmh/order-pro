using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Catalog;

public sealed record UserProductCategoryParentResponse(Guid Id, string Name);

public sealed record UserProductCategoryResponse(
    Guid Id,
    string Name,
    UserProductCategoryParentResponse? Parent);

public interface ICatalogCategoryLookup
{
    Task<Result<IReadOnlyList<UserProductCategoryResponse>>> GetByIdsAsync(
        IReadOnlyList<Guid> categoryIds,
        string accessToken,
        CancellationToken cancellationToken);
}
