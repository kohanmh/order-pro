using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

public partial class SeedCustomersAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'customers-read', N'customers-manage', N'customers-credit', N'customers-access', " +
        "N'customers-geography', N'customers-master-data', N'customers-import', N'customers-export'";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'customers-read', N'نمایش مشتریان', N'Customers', N'مشتریان'),
                (N'customers-manage', N'مدیریت مشتریان و فروشگاه‌ها', N'Customers', N'مشتریان'),
                (N'customers-credit', N'مدیریت اعتبار مشتری', N'Customers', N'مشتریان'),
                (N'customers-access', N'مدیریت دسترسی مشتری', N'Customers', N'مشتریان'),
                (N'customers-geography', N'مدیریت جغرافیا', N'Customers', N'مشتریان'),
                (N'customers-master-data', N'مدیریت داده‌های پایه مشتری', N'Customers', N'مشتریان'),
                (N'customers-import', N'ورود داده‌های مشتری', N'Customers', N'مشتریان'),
                (N'customers-export', N'خروجی داده‌های مشتری', N'Customers', N'مشتریان')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Customers', N'مشتریان', source.Resource, source.ResourceFa);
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

    /// <inheritdoc />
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
