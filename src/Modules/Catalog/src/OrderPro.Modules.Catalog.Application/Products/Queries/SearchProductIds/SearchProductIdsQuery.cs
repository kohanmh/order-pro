using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;

public sealed record SearchProductIdsQuery(string SearchTerm, bool IncludeInactive = false) : IQuery<IReadOnlyList<Guid>>;
