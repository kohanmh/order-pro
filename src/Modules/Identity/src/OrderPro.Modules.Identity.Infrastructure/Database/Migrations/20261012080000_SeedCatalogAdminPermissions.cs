using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Identity.Infrastructure.Database;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

[DbContext(typeof(IdentityDbContext))]
[Migration("20261012080000_SeedCatalogAdminPermissions")]
public partial class SeedCatalogAdminPermissions : Migration
{
        private const string PermissionNames =
            "N'brands-read', N'brands-create', N'brands-update', N'brands-delete', N'categories-read', N'categories-create', N'categories-update', N'categories-delete', N'tax-rates-read', N'tax-rates-create', N'tax-rates-update', N'tax-rates-delete', N'homepage-sections-read', N'homepage-sections-create', N'homepage-sections-update', N'homepage-sections-delete', N'product-images-read', N'product-images-create', N'product-images-update', N'product-images-delete', N'wishlist-read', N'wishlist-delete', N'catalog-media-upload', N'catalog-maintenance'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                MERGE [identity].Permissions AS target
                USING (VALUES
                    (N'brands-read', N'نمایش برندها', N'Brands', N'برندها'),
                    (N'brands-create', N'ثبت برند', N'Brands', N'برندها'),
                    (N'brands-update', N'ویرایش برند', N'Brands', N'برندها'),
                    (N'brands-delete', N'حذف برند', N'Brands', N'برندها'),
                    (N'categories-read', N'نمایش دسته‌بندی', N'Categories', N'دسته‌بندی'),
                    (N'categories-create', N'ثبت دسته‌بندی', N'Categories', N'دسته‌بندی'),
                    (N'categories-update', N'ویرایش دسته‌بندی', N'Categories', N'دسته‌بندی'),
                    (N'categories-delete', N'حذف دسته‌بندی', N'Categories', N'دسته‌بندی'),
                    (N'tax-rates-read', N'نمایش نرخ مالیات', N'TaxRates', N'نرخ مالیات'),
                    (N'tax-rates-create', N'ثبت نرخ مالیات', N'TaxRates', N'نرخ مالیات'),
                    (N'tax-rates-update', N'ویرایش نرخ مالیات', N'TaxRates', N'نرخ مالیات'),
                    (N'tax-rates-delete', N'حذف نرخ مالیات', N'TaxRates', N'نرخ مالیات'),
                    (N'homepage-sections-read', N'نمایش بخش صفحه اصلی', N'Homepage', N'صفحه اصلی'),
                    (N'homepage-sections-create', N'ثبت بخش صفحه اصلی', N'Homepage', N'صفحه اصلی'),
                    (N'homepage-sections-update', N'ویرایش بخش صفحه اصلی', N'Homepage', N'صفحه اصلی'),
                    (N'homepage-sections-delete', N'حذف بخش صفحه اصلی', N'Homepage', N'صفحه اصلی'),
                    (N'product-images-read', N'نمایش تصاویر محصول', N'ProductImages', N'تصاویر محصول'),
                    (N'product-images-create', N'ثبت تصویر محصول', N'ProductImages', N'تصاویر محصول'),
                    (N'product-images-update', N'ویرایش تصویر محصول', N'ProductImages', N'تصاویر محصول'),
                    (N'product-images-delete', N'حذف تصویر محصول', N'ProductImages', N'تصاویر محصول'),
                    (N'wishlist-read', N'نمایش علاقه‌مندی', N'Wishlist', N'علاقه‌مندی'),
                    (N'wishlist-delete', N'حذف علاقه‌مندی', N'Wishlist', N'علاقه‌مندی'),
                    (N'catalog-media-upload', N'بارگذاری تصویر کاتالوگ', N'Media', N'تصویر'),
                    (N'catalog-maintenance', N'نگهداری کاتالوگ', N'Maintenance', N'نگهداری')
                ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
                ON target.Name = source.Name
                WHEN NOT MATCHED THEN
                    INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                    VALUES (source.Name, source.DisplayNameFa, 1, N'Catalog', N'کاتالوگ', source.Resource, source.ResourceFa);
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
