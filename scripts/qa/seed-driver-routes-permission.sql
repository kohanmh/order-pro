-- Grant driver mobile API permission without a new EF migration.
-- Required after Ordering Presentation requires "driver-routes" on /v1/driver/*.
-- Application = 4 is Driver (OrderPro.Modules.Identity.Domain.Roles.ApplicationType).

MERGE [identity].Permissions AS target
USING (VALUES
    (N'driver-routes', N'مسیر راننده', N'Ordering', N'سفارش')
) AS source (Name, DisplayNameFa, Resource, ResourceFa)
ON target.Name = source.Name
WHEN MATCHED THEN
    UPDATE SET
        DisplayNameFa = source.DisplayNameFa,
        Application = 4,
        Module = N'Ordering',
        ModuleFa = N'سفارش',
        Resource = source.Resource,
        ResourceFa = source.ResourceFa
WHEN NOT MATCHED THEN
    INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
    VALUES (source.Name, source.DisplayNameFa, 4, N'Ordering', N'سفارش', source.Resource, source.ResourceFa);

INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE p.Name = N'driver-routes'
  AND (
        r.Application = 4
        OR r.Name IN (N'Driver', N'راننده', N'Super User')
      )
  AND NOT EXISTS (
      SELECT 1
      FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

-- Optional: clear stuck customer tokens by forcing re-login after role change.
-- SELECT u.UserName, r.Name
-- FROM [identity].Users AS u
-- INNER JOIN [identity].UserRoles AS ur ON ur.UserId = u.Id
-- INNER JOIN [identity].Roles AS r ON r.Id = ur.RoleId
-- WHERE r.Application = 4;
