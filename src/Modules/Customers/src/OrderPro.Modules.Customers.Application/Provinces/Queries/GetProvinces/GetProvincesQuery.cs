using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

public sealed record GetProvincesQuery(
    int Page,
    int PageSize,
    int? CountryId,
    string SearchTerm = "") : IQuery<PaginatedResult<ProvinceResponse>>;
