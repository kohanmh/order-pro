using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;

public sealed record GetUserProductCategoriesQuery(Guid UserId) : IQuery<IReadOnlyList<Guid>>;
