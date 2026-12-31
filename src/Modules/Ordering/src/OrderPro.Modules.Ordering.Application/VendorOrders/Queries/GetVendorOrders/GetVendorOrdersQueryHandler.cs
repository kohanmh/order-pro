using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

internal sealed class GetVendorOrdersQueryHandler(
    IVendorOrdersQueryRepository repository,
    IPricingVendorDirectoryApi pricing)
    : IQueryHandler<GetVendorOrdersQuery, PaginatedResult<VendorOrderListItemResponse>>
{
    public async Task<Result<PaginatedResult<VendorOrderListItemResponse>>> Handle(
        GetVendorOrdersQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm,
            defaultPageSize: 25);
        string? search = term.Length == 0 ? null : term;

        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out VendorOrderStatus parsed))
        {
            status = parsed.ToString();
        }

        Guid[] matchedBranchIds = [];
        if (search is not null)
        {
            matchedBranchIds =
            [
                .. (await pricing.SearchVendorBranchIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasBranchMatch = matchedBranchIds.Length > 0;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.VendorOrderStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        (int totalCount, IReadOnlyList<Row> rows) = await repository.GetVendorOrdersAsync(request, status, search, hasBranchMatch, matchedBranchIds, hasStatusMatch, matchedStatuses, page, pageSize, cancellationToken);

        Guid[] branchIds =
        [
            .. rows.Select(row => row.VendorBranchId).Where(id => id != Guid.Empty).Distinct()
        ];
        var branches = (await pricing.LookupVendorBranchesAsync(branchIds, cancellationToken))
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        List<VendorOrderListItemResponse> items = [.. rows.Select(row => Map(row, branches))];
        return new PaginatedResult<VendorOrderListItemResponse>(items, page, pageSize, totalCount);
    }

    private static VendorOrderListItemResponse Map(
        Row row,
        Dictionary<Guid, PricingVendorBranchLookup> branches)
    {
        VendorOrderVendorBranchRef vendorBranch = branches.TryGetValue(row.VendorBranchId, out PricingVendorBranchLookup? branch)
            ? new VendorOrderVendorBranchRef(
                branch.Id,
                branch.Name,
                new VendorOrderNamedRef(branch.VendorId, branch.VendorName))
            : new VendorOrderVendorBranchRef(row.VendorBranchId, string.Empty, null);

        return new VendorOrderListItemResponse(
            row.Id,
            OrderingStatusDisplay.VendorOrder(row.Status),
            row.SubtotalMinorUnits,
            RowVersionParser.ToBase64(row.RowVersion),
            row.CreatedAtUtc,
            vendorBranch,
            new VendorOrderNamedRef(row.PaymentMethodId, row.PaymentMethodName ?? string.Empty),
            new VendorOrderNamedRef(row.DeliveryMethodId, row.DeliveryMethodName ?? string.Empty),
            NamedOrNull(row.CustomerId, row.CustomerName),
            NamedOrNull(row.StoreId, row.StoreName));
    }

    private static VendorOrderNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new VendorOrderNamedRef(value, name ?? string.Empty)
            : null;

    internal sealed record Row(
        Guid Id,
        Guid VendorBranchId,
        string Status,
        Guid PaymentMethodId,
        Guid DeliveryMethodId,
        long SubtotalMinorUnits,
        byte[] RowVersion,
        DateTime CreatedAtUtc,
        string? PaymentMethodName,
        string? DeliveryMethodName,
        Guid? CustomerId,
        Guid? StoreId,
        string? CustomerName,
        string? StoreName);
}
