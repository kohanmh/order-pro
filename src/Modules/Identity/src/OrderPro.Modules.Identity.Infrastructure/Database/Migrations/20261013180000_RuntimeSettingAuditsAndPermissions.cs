using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class RuntimeSettingAuditsAndPermissions : Migration
{
    private const string PermissionNames = "N'runtime-settings-read', N'runtime-settings-manage'";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RuntimeSettingAudits",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Key = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                PreviousValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                NewValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RuntimeSettingAudits", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RuntimeSettingAudits_Key",
            schema: "identity",
            table: "RuntimeSettingAudits",
            column: "Key");

        migrationBuilder.CreateIndex(
            name: "IX_RuntimeSettingAudits_OccurredAtUtc",
            schema: "identity",
            table: "RuntimeSettingAudits",
            column: "OccurredAtUtc");

        migrationBuilder.Sql(
            """
            MERGE [identity].Permissions AS target
            USING (VALUES
                (N'runtime-settings-read', N'مشاهده تنظیمات سامانه', N'Configuration', N'پیکربندی'),
                (N'runtime-settings-manage', N'ویرایش تنظیمات سامانه', N'Configuration', N'پیکربندی')
            ) AS source (Name, DisplayNameFa, Resource, ResourceFa)
            ON target.Name = source.Name
            WHEN NOT MATCHED THEN
                INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
                VALUES (source.Name, source.DisplayNameFa, 1, N'Configuration', N'پیکربندی', source.Resource, source.ResourceFa);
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

        migrationBuilder.DropTable(
            name: "RuntimeSettingAudits",
            schema: "identity");
    }
}
