using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

internal sealed class GetVendorOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVendorOrdersQuery, IReadOnlyList<VendorOrderResponse>>
{
    public async Task<Result<IReadOnlyList<VendorOrderResponse>>> Handle(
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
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
                v.RowVersion
            FROM [ordering].VendorOrders AS v
            WHERE (@OrderId IS NULL OR v.OrderId = @OrderId)
              AND (@VendorBranchId IS NULL OR v.VendorBranchId = @VendorBranchId)
              AND (@Status IS NULL OR v.Status = @Status)
            ORDER BY v.CreatedAtUtc DESC, v.Id DESC;
            """;

        List<Row> rows = (await connection.QueryAsync<Row>(
            sql,
            new { request.OrderId, request.VendorBranchId, Status = status })).AsList();

        return rows.Select(row => new VendorOrderResponse(
            row.Id,
            row.OrderId,
            row.VendorBranchId,
            row.Status,
            row.PaymentMethodId,
            row.DeliveryMethodId,
            row.SubtotalMinorUnits,
            row.Notes,
            RowVersionParser.ToBase64(row.RowVersion),
            false)).ToArray();
    }

    private sealed record Row(
        Guid Id,
        Guid OrderId,
        Guid VendorBranchId,
        string Status,
        Guid PaymentMethodId,
        Guid DeliveryMethodId,
        long SubtotalMinorUnits,
        string Notes,
        byte[] RowVersion);
}
