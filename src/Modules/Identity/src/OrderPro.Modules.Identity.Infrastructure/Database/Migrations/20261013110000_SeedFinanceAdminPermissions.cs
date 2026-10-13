using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

[Migration("20261013110000_SeedFinanceAdminPermissions")]
public class SeedFinanceAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'invoices:read', N'finance:write', N'finance-payments:write', N'finance-reversals:write', " +
        "N'finance-credits:write', N'finance-wallets:write', N'finance-topups:review', " +
        "N'finance-credit-notes:write', N'finance-reconciliation:read', N'finance-reconciliation:write'";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'invoices:read', N'مشاهده اسناد مالی', N'Finance', N'مالی'),
                (N'finance:write', N'عملیات مالی', N'Finance', N'مالی'),
                (N'finance-payments:write', N'ثبت پرداخت', N'Finance', N'مالی'),
                (N'finance-reversals:write', N'برگشت پرداخت', N'Finance', N'مالی'),
                (N'finance-credits:write', N'مدیریت اعتبار', N'Finance', N'مالی'),
                (N'finance-wallets:write', N'مدیریت کیف پول', N'Finance', N'مالی'),
                (N'finance-topups:review', N'تأیید شارژ کیف پول', N'Finance', N'مالی'),
                (N'finance-credit-notes:write', N'سند بستانکاری', N'Finance', N'مالی'),
                (N'finance-reconciliation:read', N'مشاهده مغایرت‌گیری', N'Finance', N'مالی'),
                (N'finance-reconciliation:write', N'پیگیری مغایرت‌گیری', N'Finance', N'مالی')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Finance', N'مالی', source.Resource, source.ResourceFa);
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
