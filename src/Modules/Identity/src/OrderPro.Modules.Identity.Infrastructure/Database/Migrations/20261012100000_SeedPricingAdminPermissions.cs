using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

public partial class SeedPricingAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'vendors-read', N'vendors-create', N'vendors-update', N'vendors-delete', N'vendors-import', N'vendors-export', " +
        "N'vendor-branches-read', N'vendor-branches-create', N'vendor-branches-update', N'vendor-branches-delete', N'vendor-branches-import', N'vendor-branches-export', " +
        "N'vendor-products-read', N'vendor-products-create', N'vendor-products-update', N'vendor-products-delete', N'vendor-products-import', N'vendor-products-export', " +
        "N'vendor-prices-read', N'vendor-prices-create', N'vendor-prices-update', N'vendor-prices-delete'";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'vendors-read', N'نمایش تأمین‌کنندگان', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendors-create', N'ثبت تأمین‌کننده', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendors-update', N'ویرایش تأمین‌کننده', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendors-delete', N'حذف تأمین‌کننده', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendors-import', N'ورود تأمین‌کنندگان', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendors-export', N'خروجی تأمین‌کنندگان', N'Vendors', N'تأمین‌کنندگان'),
                (N'vendor-branches-read', N'نمایش شعبه‌های تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-branches-create', N'ثبت شعبه تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-branches-update', N'ویرایش شعبه تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-branches-delete', N'حذف شعبه تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-branches-import', N'ورود شعبه‌های تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-branches-export', N'خروجی شعبه‌های تأمین‌کننده', N'VendorBranches', N'شعبه‌های تأمین‌کننده'),
                (N'vendor-products-read', N'نمایش محصولات تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-products-create', N'ثبت محصول تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-products-update', N'ویرایش محصول تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-products-delete', N'حذف محصول تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-products-import', N'ورود محصولات تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-products-export', N'خروجی محصولات تأمین‌کننده', N'VendorProducts', N'محصولات تأمین‌کننده'),
                (N'vendor-prices-read', N'نمایش قیمت‌های تأمین‌کننده', N'VendorPrices', N'قیمت‌های تأمین‌کننده'),
                (N'vendor-prices-create', N'ثبت قیمت تأمین‌کننده', N'VendorPrices', N'قیمت‌های تأمین‌کننده'),
                (N'vendor-prices-update', N'ویرایش قیمت تأمین‌کننده', N'VendorPrices', N'قیمت‌های تأمین‌کننده'),
                (N'vendor-prices-delete', N'حذف قیمت تأمین‌کننده', N'VendorPrices', N'قیمت‌های تأمین‌کننده')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Pricing', N'قیمت‌گذاری', source.Resource, source.ResourceFa);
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
