using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

public partial class SeedMarketingIntelAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'marketing-intel-read', N'marketing-intel-campaigns-manage', N'marketing-intel-campaigns-approve', N'marketing-intel-segments-run', N'marketing-intel-segments-export', N'marketing-intel-webhooks-manage', N'marketing-intel-kill-switch'";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'marketing-intel-read', N'مشاهده هوش بازاریابی', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-campaigns-manage', N'مدیریت کمپین‌ها', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-campaigns-approve', N'تأیید کمپین', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-segments-run', N'اجرای سگمنت', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-segments-export', N'خروجی مخاطبان', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-webhooks-manage', N'مدیریت وب‌هوک', N'MarketingIntel', N'هوش بازاریابی'),
                (N'marketing-intel-kill-switch', N'کلید توقف کانال', N'MarketingIntel', N'هوش بازاریابی')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'MarketingIntel', N'هوش بازاریابی', source.Resource, source.ResourceFa);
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
