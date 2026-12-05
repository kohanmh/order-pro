using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

internal sealed class GetVendorOrdersQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranchLookup)
    : IQueryHandler<GetVendorOrdersQuery, IReadOnlyList<VendorOrderListItemResponse>>
{
    public async Task<Result<IReadOnlyList<VendorOrderListItemResponse>>> Handle(
        GetVendorOrdersQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out VendorOrderStatus parsed))
        {
            status = parsed.ToString();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (500)
                v.Id,
                v.OrderId,
                v.VendorBranchId,
                v.Status,
                v.PaymentMethodId,
                v.DeliveryMethodId,
                v.SubtotalMinorUnits,
                v.Notes,
                v.RowVersion,
                v.CreatedAtUtc,
                pm.Name AS PaymentMethodName,
                dm.Name AS DeliveryMethodName,
                o.CustomerId,
                o.StoreId,
                o.CustomerNameSnapshot AS CustomerName,
                o.StoreNameSnapshot AS StoreName
            FROM [ordering].VendorOrders AS v
            LEFT JOIN [ordering].PaymentMethods AS pm ON pm.Id = v.PaymentMethodId
            LEFT JOIN [ordering].DeliveryMethods AS dm ON dm.Id = v.DeliveryMethodId
            LEFT JOIN [ordering].Orders AS o ON o.Id = v.OrderId
            WHERE (@OrderId IS NULL OR v.OrderId = @OrderId)
              AND (@VendorBranchId IS NULL OR v.VendorBranchId = @VendorBranchId)
              AND (@Status IS NULL OR v.Status = @Status)
            ORDER BY v.CreatedAtUtc DESC, v.Id DESC;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            sql,
            new { request.OrderId, request.VendorBranchId, Status = status }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranchLookup.GetByIdsAsync(
            rows.Select(row => row.VendorBranchId).Distinct().ToArray(),
            request.AccessToken,
            cancellationToken);

        return rows.Select(row => Map(row, branches)).ToArray();
    }

    private static VendorOrderListItemResponse Map(
        Row row,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches)
    {
        VendorOrderVendorBranchRef vendorBranch = branches.TryGetValue(row.VendorBranchId, out VendorBranchLookupItem? branch)
            ? new VendorOrderVendorBranchRef(
                branch.Id,
                branch.Name,
                new VendorOrderNamedRef(branch.VendorId, branch.VendorName))
            : new VendorOrderVendorBranchRef(row.VendorBranchId, string.Empty, null);

        return new VendorOrderListItemResponse(
            row.Id,
            row.OrderId,
            OrderingStatusDisplay.VendorOrder(row.Status),
            row.SubtotalMinorUnits,
            row.Notes,
            RowVersionParser.ToBase64(row.RowVersion),
            false,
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
        Guid OrderId,
        Guid VendorBranchId,
        string Status,
        Guid PaymentMethodId,
        Guid DeliveryMethodId,
        long SubtotalMinorUnits,
        string Notes,
        byte[] RowVersion,
        DateTime CreatedAtUtc,
        string? PaymentMethodName,
        string? DeliveryMethodName,
        Guid? CustomerId,
        Guid? StoreId,
        string? CustomerName,
        string? StoreName);
}
