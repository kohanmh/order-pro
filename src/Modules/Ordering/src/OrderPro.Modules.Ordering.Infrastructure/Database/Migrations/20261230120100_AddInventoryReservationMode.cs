using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Database.Sql;

#nullable disable

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddInventoryReservationMode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(OrderingSqlScripts.DistributorOrderingUpgrade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DECLARE @default sysname;
            SELECT @default = dc.name
            FROM sys.default_constraints AS dc
            INNER JOIN sys.columns AS c ON c.default_object_id = dc.object_id
            WHERE dc.parent_object_id = OBJECT_ID(N'ordering.Orders')
              AND c.name = N'InventoryReservationMode';
            IF @default IS NOT NULL
                EXEC(N'ALTER TABLE ordering.Orders DROP CONSTRAINT ' + QUOTENAME(@default) + N';');
            IF COL_LENGTH(N'ordering.Orders', N'InventoryReservationMode') IS NOT NULL
                ALTER TABLE ordering.Orders DROP COLUMN InventoryReservationMode;
            """);
    }
}
