using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;

public sealed record GetModelsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<ModelItemResponse>>;
