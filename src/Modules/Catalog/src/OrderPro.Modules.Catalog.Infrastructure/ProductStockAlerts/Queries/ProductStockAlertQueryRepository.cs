using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

namespace OrderPro.Modules.Catalog.Infrastructure.ProductStockAlerts;

internal sealed class ProductStockAlertQueryRepository(IDapperQueryExecutor<CatalogQueryModule> executor)
    : IProductStockAlertQueryRepository
{
    public async Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(
        Guid userId, Guid customerId, Guid storeId, IReadOnlyCollection<Guid> vendorProductIds,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty || vendorProductIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        const string sql = """
            SELECT DISTINCT alert.VendorProductId
            FROM [catalog].ProductStockAlerts AS alert
            WHERE alert.UserId = @UserId
              AND alert.CustomerId = @CustomerId
              AND alert.StoreId = @StoreId
              AND alert.Status = @PendingStatus
              AND alert.VendorProductId IN (
                  SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@VendorProductIds)
              );
            """;

        IReadOnlyList<Guid> pendingIds = await executor.QueryAsync<Guid>(
            QueryConsistency.Eventual,
            "catalog.ProductStockAlerts.PendingVendorProducts",
            sql,
            new
            {
                UserId = userId,
                CustomerId = customerId,
                StoreId = storeId,
                PendingStatus = (int)ProductStockAlertStatus.Pending,
                VendorProductIds = JsonSerializer.Serialize(vendorProductIds.Distinct())
            },
            cancellationToken);

        return pendingIds.ToHashSet();
    }
}
