using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Inventory.Infrastructure.Database.Sql;

#nullable disable

namespace OrderPro.Modules.Inventory.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddDistributorAtomicReservation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(InventorySqlScripts.SchemaUpgrade);
        foreach (string procedure in InventorySqlScripts.AllProcedures)
        {
            migrationBuilder.Sql(procedure);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'inventory.DistributorOrderReservations', N'U') IS NOT NULL
               AND EXISTS (SELECT 1 FROM inventory.DistributorOrderReservations WHERE ReservationState = 0)
                THROW 51020, 'Inventory.ActiveDistributorReservation', 1;
            """);
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_ApplyDistributorStockSnapshot;");
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_RecordDistributorDispatchResult;");
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_ClaimDistributorOrders;");
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_MarkDistributorOrdersReadyToSend;");
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_CancelDistributorOrderReservation;");
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS inventory.usp_ReserveDistributorOrderStock;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorDispatchBatchItems;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorDispatchBatches;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorOrderReservations;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorTransferEvents;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorStockSyncBatches;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorStockSyncState;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS inventory.DistributorOrderTransfers;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_DistributorReserved_Lte_Reserved;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_DistributorReserved_NonNegative;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_OnHand_NonNegative;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_Reserved_NonNegative;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_Quarantined_NonNegative;");
        migrationBuilder.Sql("ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS DF_Stocks_DistributorReservedQuantity;");
        migrationBuilder.Sql("ALTER TABLE inventory.Warehouses DROP CONSTRAINT IF EXISTS DF_Warehouses_IsDistributorManaged;");
        migrationBuilder.DropColumn(name: "DistributorReservedQuantity", schema: "inventory", table: "Stocks");
        migrationBuilder.DropColumn(name: "IsDistributorManaged", schema: "inventory", table: "Warehouses");
    }
}
