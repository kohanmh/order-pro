using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddVolumeGiftChoices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TABLE [ordering].[CartVolumeGiftChoices] (
                [Id] uniqueidentifier NOT NULL,
                [CartId] uniqueidentifier NOT NULL,
                [VendorBranchId] uniqueidentifier NOT NULL,
                [DiscountId] uniqueidentifier NOT NULL,
                [TierId] uniqueidentifier NOT NULL,
                [OptionId] uniqueidentifier NULL,
                [Waived] bit NOT NULL,
                [ChosenAtUtc] datetime2 NOT NULL,
                CONSTRAINT [PK_CartVolumeGiftChoices] PRIMARY KEY ([Id])
            );
            CREATE UNIQUE INDEX [IX_CartVolumeGiftChoices_CartId_VendorBranchId_DiscountId]
                ON [ordering].[CartVolumeGiftChoices] ([CartId], [VendorBranchId], [DiscountId]);
            CREATE TABLE [ordering].[OrderVolumeGiftDecisions] (
                [Id] uniqueidentifier NOT NULL,
                [OrderId] uniqueidentifier NOT NULL,
                [VendorBranchId] uniqueidentifier NOT NULL,
                [DiscountId] uniqueidentifier NOT NULL,
                [TierId] uniqueidentifier NOT NULL,
                [OptionId] uniqueidentifier NULL,
                [Waived] bit NOT NULL,
                CONSTRAINT [PK_OrderVolumeGiftDecisions] PRIMARY KEY ([Id])
            );
            CREATE UNIQUE INDEX [IX_OrderVolumeGiftDecisions_OrderId_DiscountId]
                ON [ordering].[OrderVolumeGiftDecisions] ([OrderId], [DiscountId]);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CartVolumeGiftChoices", schema: "ordering");
        migrationBuilder.DropTable(name: "OrderVolumeGiftDecisions", schema: "ordering");
    }
}
