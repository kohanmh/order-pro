using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Identity;

public sealed record ProductCategoryGrant(bool Restricted, IReadOnlyList<Guid> Roots);

public interface IUserProductAccess
{
    Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class CatalogIdentityOptions
{
    public const string SectionName = "Catalog:Identity";

    public string BaseUrl { get; init; } = string.Empty;

    public string InternalApiKey { get; init; } = string.Empty;
}
