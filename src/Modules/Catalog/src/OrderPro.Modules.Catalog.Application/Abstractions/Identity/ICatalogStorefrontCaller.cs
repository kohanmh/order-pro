using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Identity;

public interface ICatalogStorefrontCaller
{
    Task<Result<ClaimsPrincipal>> AuthorizeAsync(Guid userId, bool requireCatalogRead, CancellationToken cancellationToken);
}
