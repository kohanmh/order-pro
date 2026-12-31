using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.Identity.Application.Otps.Queries;

namespace OrderPro.Modules.Identity.Application.Otps.Queries.GetAdminOtpCodes;

internal sealed class GetAdminOtpCodesQueryHandler(IOtpAdminQueryRepository queries)
    : IQueryHandler<GetAdminOtpCodesQuery, PaginatedResult<OtpCodeAdminItemResponse>>
{
    public async Task<Result<PaginatedResult<OtpCodeAdminItemResponse>>> Handle(
        GetAdminOtpCodesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<OtpCodeAdminItemResponse> pageRows) = await queries.GetPageAsync(term, page, pageSize, cancellationToken);
        var items = pageRows.ToList();
        return new PaginatedResult<OtpCodeAdminItemResponse>(items, page, pageSize, totalCount);
    }
}
