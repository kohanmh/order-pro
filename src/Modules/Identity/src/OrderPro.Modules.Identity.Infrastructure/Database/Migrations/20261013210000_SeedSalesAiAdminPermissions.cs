using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

public partial class SeedSalesAiAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'sales-ai:read', N'sales-ai:write', N'sales-ai:offers:approve', N'sales-ai:visits:write'";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'sales-ai:read', N'خواندن فروشنده هوشمند', N'SalesAi', N'فروشنده هوشمند'),
                (N'sales-ai:write', N'مدیریت فروشنده هوشمند', N'SalesAi', N'فروشنده هوشمند'),
                (N'sales-ai:offers:approve', N'تأیید پیشنهاد فروش هوشمند', N'SalesAi', N'فروشنده هوشمند'),
                (N'sales-ai:visits:write', N'مدیریت ویزیت فروش هوشمند', N'SalesAi', N'فروشنده هوشمند')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'SalesAi', N'فروشنده هوشمند', source.Resource, source.ResourceFa);
            """);

        migrationBuilder.Sql(
            $"""
            INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
            SELECT r.Id, p.Id
            FROM [identity].Roles AS r
            CROSS JOIN [identity].Permissions AS p
            WHERE r.Name = N'Super User'
              AND p.Name IN ({PermissionNames})
              AND NOT EXISTS (
                  SELECT 1
                  FROM [identity].RolePermissions AS rp
                  WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            $"""
            DELETE rp
            FROM [identity].RolePermissions AS rp
            INNER JOIN [identity].Permissions AS p ON p.Id = rp.PermissionId
            WHERE p.Name IN ({PermissionNames});

            DELETE FROM [identity].Permissions
            WHERE Name IN ({PermissionNames});
            """);
    }
}
