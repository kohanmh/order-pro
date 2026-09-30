using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;

public sealed record GetUserProductCategoryDetailsQuery(Guid UserId, string AccessToken)
    : IQuery<IReadOnlyList<UserProductCategoryResponse>>;
