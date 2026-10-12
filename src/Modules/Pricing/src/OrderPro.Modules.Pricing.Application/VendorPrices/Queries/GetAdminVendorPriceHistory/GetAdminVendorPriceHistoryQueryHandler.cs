using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;

internal sealed class GetAdminVendorPriceHistoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVendorPriceHistoryQuery, IReadOnlyList<VendorPriceHistoryResponse>>
{
    public async Task<Result<IReadOnlyList<VendorPriceHistoryResponse>>> Handle(
        GetAdminVendorPriceHistoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        bool exists = await connection.ExecuteScalarAsync<int>(
            "SELECT CASE WHEN EXISTS (SELECT 1 FROM [pricing].VendorPrices WHERE Id = @Id) THEN 1 ELSE 0 END;",
            new { Id = request.VendorPriceId }) == 1;

        if (!exists)
        {
            return Result.Failure<IReadOnlyList<VendorPriceHistoryResponse>>(
                VendorPriceErrors.NotFound(request.VendorPriceId));
        }

        const string sql =
            """
            SELECT
                Id,
                VendorPriceId,
                VendorProductId,
                CustomerId,
                StoreId,
                MinimumQuantity,
                Price,
                UnitCost,
                ValidFromUtc,
                ValidUntilUtc,
                IsActive,
                ChangeKind,
                ChangedByUserId,
                ChangedAtUtc
            FROM [pricing].VendorPriceHistories
            WHERE VendorPriceId = @VendorPriceId
            ORDER BY ChangedAtUtc DESC, Id DESC;
            """;

        List<HistoryRow> rows = (await connection.QueryAsync<HistoryRow>(
            sql,
            new { request.VendorPriceId })).AsList();

        return rows
            .Select(row => new VendorPriceHistoryResponse(
                row.Id,
                row.VendorPriceId,
                row.VendorProductId,
                row.CustomerId,
                row.StoreId,
                row.MinimumQuantity,
                row.Price,
                row.UnitCost,
                row.ValidFromUtc,
                row.ValidUntilUtc,
                row.IsActive,
                row.ChangeKind,
                row.ChangedByUserId,
                row.ChangedAtUtc,
                ScopeKind(row.CustomerId, row.StoreId)))
            .ToList();
    }

    private static string ScopeKind(Guid? customerId, Guid? storeId)
    {
        if (storeId.HasValue)
        {
            return "store";
        }

        if (customerId.HasValue)
        {
            return "customer";
        }

        return "global";
    }

    private sealed record HistoryRow(
        Guid Id,
        Guid VendorPriceId,
        Guid VendorProductId,
        Guid? CustomerId,
        Guid? StoreId,
        int MinimumQuantity,
        decimal Price,
        decimal UnitCost,
        DateTime ValidFromUtc,
        DateTime? ValidUntilUtc,
        bool IsActive,
        string ChangeKind,
        Guid? ChangedByUserId,
        DateTime ChangedAtUtc);
}
