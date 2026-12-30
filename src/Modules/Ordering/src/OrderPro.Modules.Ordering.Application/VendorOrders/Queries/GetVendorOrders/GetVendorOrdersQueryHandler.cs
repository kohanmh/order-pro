using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

internal sealed class GetVendorOrdersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].VendorOrders AS v
            LEFT JOIN [ordering].PaymentMethods AS pm ON pm.Id = v.PaymentMethodId
            LEFT JOIN [ordering].DeliveryMethods AS dm ON dm.Id = v.DeliveryMethodId
            LEFT JOIN [ordering].Orders AS o ON o.Id = v.OrderId
            WHERE (@OrderId IS NULL OR v.OrderId = @OrderId)
              AND (@VendorBranchId IS NULL OR v.VendorBranchId = @VendorBranchId)
              AND (@Status IS NULL OR v.Status = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.OrderId) LIKE N'%' + @Search + N'%'
                    OR o.CustomerNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.StoreNameSnapshot LIKE N'%' + @Search + N'%'
                    OR o.VendorNameSnapshot LIKE N'%' + @Search + N'%'
                    OR pm.Name LIKE N'%' + @Search + N'%'
                    OR dm.Name LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND v.VendorBranchId IN @BranchIds)
                    OR (@HasStatusMatch = 1 AND v.Status IN @Statuses)
                  )
            """;

        var filter = new
        {
            request.OrderId,
            request.VendorBranchId,
            Status = status,
            Search = search,
            HasBranchMatch = hasBranchMatch ? 1 : 0,
            BranchIds = hasBranchMatch ? matchedBranchIds : [Guid.Empty],
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                v.Id AS {nameof(Row.Id)},
                v.VendorBranchId AS {nameof(Row.VendorBranchId)},
                v.Status AS {nameof(Row.Status)},
                v.PaymentMethodId AS {nameof(Row.PaymentMethodId)},
                v.DeliveryMethodId AS {nameof(Row.DeliveryMethodId)},
                v.SubtotalMinorUnits AS {nameof(Row.SubtotalMinorUnits)},
                v.RowVersion AS {nameof(Row.RowVersion)},
                v.CreatedAtUtc AS {nameof(Row.CreatedAtUtc)},
                pm.Name AS {nameof(Row.PaymentMethodName)},
                dm.Name AS {nameof(Row.DeliveryMethodName)},
                o.CustomerId AS {nameof(Row.CustomerId)},
                o.StoreId AS {nameof(Row.StoreId)},
                o.CustomerNameSnapshot AS {nameof(Row.CustomerName)},
                o.StoreNameSnapshot AS {nameof(Row.StoreName)}
            {baseSql}
            ORDER BY v.CreatedAtUtc DESC, v.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            request.OrderId,
            request.VendorBranchId,
            Status = status,
            Search = search,
            filter.HasBranchMatch,
            filter.BranchIds,
            filter.HasStatusMatch,
            filter.Statuses,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            dataSql,
            parameters,
            cancellationToken: cancellationToken))).AsList();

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

    private sealed record Row(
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
