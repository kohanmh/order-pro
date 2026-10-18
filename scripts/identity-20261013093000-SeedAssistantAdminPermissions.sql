-- Identity: Seed Assistant admin permissions for Super User
-- MigrationId: 20261013093000_SeedAssistantAdminPermissions
-- Codes match OrderPro.Modules.Assistant.Presentation.Permissions
-- Safe to re-run (MERGE + NOT EXISTS).

BEGIN TRANSACTION;

MERGE [identity].Permissions AS target
USING (VALUES
    (N'assistant-audit-read', N'مشاهده ممیزی دستیار', N'Assistant', N'دستیار'),
    (N'assistant-memory-manage', N'مدیریت حافظه دستیار', N'Assistant', N'دستیار'),
    (N'assistant-conversation-close', N'بستن گفتگوی دستیار', N'Assistant', N'دستیار')
) AS source (Name, DisplayNameFa, Resource, ResourceFa)
ON target.Name = source.Name
WHEN NOT MATCHED THEN
    INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
    VALUES (source.Name, source.DisplayNameFa, 1, N'Assistant', N'دستیار', source.Resource, source.ResourceFa);

INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Super User'
  AND p.Name IN (
      N'assistant-audit-read',
      N'assistant-memory-manage',
      N'assistant-conversation-close')
  AND NOT EXISTS (
      SELECT 1
      FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

IF NOT EXISTS (
    SELECT 1
    FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013093000_SeedAssistantAdminPermissions')
BEGIN
    INSERT INTO [identity].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261013093000_SeedAssistantAdminPermissions', N'10.0.11');
END

COMMIT TRANSACTION;
