using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

internal sealed class GetAdminDiscountUsagesQueryHandler(
    IDiscountLedgerQueryRepository queries,
    ICustomersClient customers,
    ICustomerDirectoryApi customerApi)
    : IQueryHandler<GetAdminDiscountUsagesQuery, PaginatedResult<DiscountUsageAdminResponse>>
{
    public async Task<Result<PaginatedResult<DiscountUsageAdminResponse>>> Handle(
        GetAdminDiscountUsagesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customerApi.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        (int totalCount, IReadOnlyList<DiscountUsageRow> rows) = await queries.GetUsagePageAsync(search, matchedCustomerIds, page, pageSize, request.CreatedFromUtc, request.CreatedToUtc, cancellationToken);

        Guid[] customerIds = [.. rows.Select(row => row.CustomerId).Distinct()];
        IReadOnlyDictionary<Guid, string> customerNames = await customers.GetCustomerNamesAsync(
            customerIds,
            request.AccessToken,
            cancellationToken);

        var items = rows.Select(row => DiscountUsageAdminMapping.Map(row, customerNames)).ToList();
        return new PaginatedResult<DiscountUsageAdminResponse>(items, page, pageSize, totalCount);
    }
}
