using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;

public sealed record CategoryParentLookupResponse(
    Guid Id,
    string Name,
    CategoryParentLookupResponse? Parent = null);

public sealed record CategoryLookupResponse(
    Guid Id,
    string Name,
    CategoryParentLookupResponse? Parent);

public sealed record GetCategoriesByIdsQuery(IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<CategoryLookupResponse>>;
