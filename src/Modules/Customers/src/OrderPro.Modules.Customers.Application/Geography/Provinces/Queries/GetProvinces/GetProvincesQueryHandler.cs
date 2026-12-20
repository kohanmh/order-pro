using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Geography.Queries;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces;

internal sealed class GetProvincesQueryHandler(IGeographyQueryRepository repository)
    : IQueryHandler<GetProvincesQuery, PaginatedResult<ProvinceResponse>>
{
    public async Task<Result<PaginatedResult<ProvinceResponse>>> Handle(
        GetProvincesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<ProvinceResponse> items) = await repository.GetProvincePageAsync(request.CountryId, term, page, pageSize, cancellationToken);

        return new PaginatedResult<ProvinceResponse>([.. items], page, pageSize, totalCount);
    }
}
