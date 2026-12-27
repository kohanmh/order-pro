using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Engagement.Infrastructure.Database;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <summary>
/// Corrective data migration. The published independent-tier migration keeps old
/// volume rows and backfills Unit without requiring tier products. Active volume
/// schemes that still have no tier products are deactivated so they cannot run.
/// </summary>
[DbContext(typeof(EngagementDbContext))]
[Migration("20261227120000_DeactivateInvalidVolumeSchemes")]
public partial class DeactivateInvalidVolumeSchemes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE d
            SET d.[IsActive] = 0
            FROM [engagement].[Discounts] AS d
            WHERE d.[Category] = N'Volume'
              AND d.[IsActive] = 1
              AND (
                    NOT EXISTS (
                        SELECT 1
                        FROM [engagement].[DiscountTiers] AS t
                        WHERE t.[DiscountId] = d.[Id]
                    )
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].[DiscountTiers] AS t
                        WHERE t.[DiscountId] = d.[Id]
                          AND (
                                t.[TierOrder] <= 0
                                OR NOT EXISTS (
                                    SELECT 1
                                    FROM [engagement].[DiscountTierProducts] AS p
                                    WHERE p.[DiscountTierId] = t.[Id]
                                )
                          )
                    )
              );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Deactivation is intentional. Reactivation stays an admin action.
    }
}
