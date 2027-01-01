using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Database.Sql;

#nullable disable

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;

public partial class AddDistributorVendorOrderStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(OrderingSqlScripts.DistributorOrderingUpgrade);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE IF EXISTS ordering.DistributorTransferInbox;");
        migrationBuilder.Sql("DROP TABLE IF EXISTS ordering.DistributorVendorOrderStatuses;");
    }
}
