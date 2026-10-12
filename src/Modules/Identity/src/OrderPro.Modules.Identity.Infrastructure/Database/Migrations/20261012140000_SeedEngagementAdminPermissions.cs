using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

/// <summary>
/// Seeds Engagement admin policies for Super User. Model snapshot unchanged.
/// </summary>
[Migration("20261012140000_SeedEngagementAdminPermissions")]
public class SeedEngagementAdminPermissions : Migration
{
    private const string PermissionNames =
        "N'engagement-read', N'engagement-manage', N'engagement-archive', N'engagement-push-send', " +
        "N'engagement-import', N'engagement-export', N'discounts-read'";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'engagement-read', N'نمایش تعامل', N'Engagement', N'تعامل'),
                (N'engagement-manage', N'مدیریت تعامل', N'Engagement', N'تعامل'),
                (N'engagement-archive', N'آرشیو تعامل', N'Engagement', N'تعامل'),
                (N'engagement-push-send', N'ارسال پوش تعامل', N'Engagement', N'تعامل'),
                (N'engagement-import', N'ورود داده تعامل', N'Engagement', N'تعامل'),
                (N'engagement-export', N'خروجی داده تعامل', N'Engagement', N'تعامل'),
                (N'discounts-read', N'نمایش تخفیف‌ها', N'Engagement', N'تعامل')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Engagement', N'تعامل', source.Resource, source.ResourceFa);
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
