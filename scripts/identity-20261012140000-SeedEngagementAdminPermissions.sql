-- Identity: Seed Engagement admin permissions for Super User
-- MigrationId: 20261012140000_SeedEngagementAdminPermissions
-- Safe to re-run (MERGE + NOT EXISTS).

BEGIN TRANSACTION;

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

INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Super User'
  AND p.Name IN (
      N'engagement-read', N'engagement-manage', N'engagement-archive', N'engagement-push-send',
      N'engagement-import', N'engagement-export', N'discounts-read')
  AND NOT EXISTS (
      SELECT 1
      FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

IF NOT EXISTS (
    SELECT 1
    FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012140000_SeedEngagementAdminPermissions')
BEGIN
    INSERT INTO [identity].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261012140000_SeedEngagementAdminPermissions', N'10.0.11');
END

COMMIT TRANSACTION;
