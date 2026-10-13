using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

/// <summary>
/// Seeds Ordering admin policies for Super User. Model snapshot unchanged.
/// </summary>
[Migration("20261013120000_SeedOrderingAdminPermissions")]
public class SeedOrderingAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'orders-read', N'orders-transition', N'routes-manage', N'shipments-manage', " +
        "N'returns-manage', N'settlements-manage', N'ordering-settings', N'ordering-admin'";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'orders-read', N'نمایش سفارش', N'Ordering', N'سفارش'),
                (N'orders-transition', N'تغییر وضعیت سفارش', N'Ordering', N'سفارش'),
                (N'routes-manage', N'مدیریت مسیر توزیع', N'Ordering', N'سفارش'),
                (N'shipments-manage', N'مدیریت مرسوله', N'Ordering', N'سفارش'),
                (N'returns-manage', N'مدیریت مرجوعی', N'Ordering', N'سفارش'),
                (N'settlements-manage', N'تسویه مسیر', N'Ordering', N'سفارش'),
                (N'ordering-settings', N'تنظیمات سفارش', N'Ordering', N'سفارش'),
                (N'ordering-admin', N'ادمین سفارش', N'Ordering', N'سفارش')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Ordering', N'سفارش', source.Resource, source.ResourceFa);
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
