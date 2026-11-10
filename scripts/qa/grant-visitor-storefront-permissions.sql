/*
  اگر نقش Visitor از قبل ساخته شده: پرمیژن‌های استورفرانت مشترک با اپ مشتری را اضافه کن.
  (برای فروشنده که کاتالوگ/سبد را هنگام ویزیت صدا می‌زند)
*/
SET NOCOUNT ON;

INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Visitor'
  AND p.Name IN (
      N'customer-catalog:read',
      N'customer-wishlist:write',
      N'customer-pricing:read',
      N'customer-carts:write',
      N'customer-checkout:write',
      N'customer-orders:read',
      N'customer-methods:read',
      N'customer-profile:read',
      N'customer-promotions:read'
  )
  AND NOT EXISTS (
      SELECT 1 FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

SELECT r.Name, p.Name
FROM [identity].Roles AS r
INNER JOIN [identity].RolePermissions AS rp ON rp.RoleId = r.Id
INNER JOIN [identity].Permissions AS p ON p.Id = rp.PermissionId
WHERE r.Name = N'Visitor'
ORDER BY p.Name;
