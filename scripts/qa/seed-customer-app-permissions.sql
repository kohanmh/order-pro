/*
  فقط ثبت پرمیژن‌های جدید اپ‌ها + اتصال به نقش‌های سیستمی
  Application: Admin=1 | Customer=2 | Visitor=3 | Driver=4

  اجرا: کل فایل را یک‌بار روی OrderProDB بزنید.
*/

SET NOCOUNT ON;

------------------------------------------------------------
-- 1) ثبت / به‌روزرسانی پرمیژن‌ها
------------------------------------------------------------
MERGE [identity].Permissions AS t
USING (VALUES
    -- Customer (2)
    (N'customer-app:access',      N'ورود و دسترسی اپ مشتری',          2, N'Identity',       N'هویت',           N'App',        N'اپ'),
    (N'customer-catalog:read',    N'مشاهده کاتالوگ و محصولات',        2, N'Catalog',        N'کاتالوگ',         N'Catalog',    N'کاتالوگ'),
    (N'customer-wishlist:write',  N'مدیریت علاقه‌مندی',                2, N'Catalog',        N'کاتالوگ',         N'Wishlist',   N'علاقه‌مندی'),
    (N'customer-pricing:read',    N'مشاهده قیمت و پیشنهاد',            2, N'Pricing',        N'قیمت‌گذاری',      N'Pricing',    N'قیمت'),
    (N'customer-carts:write',     N'مدیریت سبد خرید',                  2, N'Ordering',       N'سفارش',           N'Carts',      N'سبد'),
    (N'customer-checkout:write',  N'ثبت و نهایی‌سازی سفارش',           2, N'Ordering',       N'سفارش',           N'Checkout',   N'تسویه'),
    (N'customer-orders:read',     N'مشاهده سفارش‌های خود',             2, N'Ordering',       N'سفارش',           N'Orders',     N'سفارش‌ها'),
    (N'customer-methods:read',    N'مشاهده روش ارسال و پرداخت',        2, N'Ordering',       N'سفارش',           N'Methods',    N'روش‌ها'),
    (N'customer-profile:read',    N'پروفایل مشتری و فروشگاه‌های مجاز', 2, N'Customers',      N'مشتریان',         N'Profile',    N'پروفایل'),
    (N'customer-finance:read',    N'مشاهده کیف‌پول و اعتبار',          2, N'Finance',        N'مالی',            N'Finance',    N'مالی'),
    (N'customer-finance:write',   N'شارژ کیف‌پول و رسید',              2, N'Finance',        N'مالی',            N'Finance',    N'مالی'),
    (N'customer-promotions:read', N'مشاهده پروموشن‌ها',                2, N'Engagement',     N'تعامل',           N'Promotions', N'پروموشن'),
    (N'customer-assistant:write', N'دستیار خرید',                      2, N'Assistant',      N'دستیار',          N'Assistant',  N'دستیار'),
    (N'customer-devices:write',   N'مدیریت دستگاه‌های خود',            2, N'Identity',       N'هویت',            N'Devices',    N'دستگاه'),
    (N'customer-push:write',      N'اشتراک اعلان پوش',                 2, N'Identity',       N'هویت',            N'Push',       N'پوش'),
    (N'customer-consents:write',  N'مدیریت رضایت بازاریابی',           2, N'MarketingIntel', N'هوش بازاریابی',   N'Consents',   N'رضایت'),

    -- Visitor (3)
    (N'visitor-app:access',       N'ورود و دسترسی حالت فروشنده',      3, N'Identity',       N'هویت',            N'App',        N'اپ'),
    (N'sales-ai:visits:write',    N'ثبت بازدید فروشنده',              3, N'SalesAi',        N'هوش فروش',        N'Visits',     N'بازدید'),

    -- Driver (4)
    (N'driver-routes',            N'مسیر و تحویل راننده',             4, N'Ordering',       N'سفارش',           N'Driver',     N'راننده')
) AS s (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
ON t.Name = s.Name
WHEN MATCHED THEN
    UPDATE SET
        DisplayNameFa = s.DisplayNameFa,
        Application   = s.Application,
        Module        = s.Module,
        ModuleFa      = s.ModuleFa,
        Resource      = s.Resource,
        ResourceFa    = s.ResourceFa
WHEN NOT MATCHED THEN
    INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
    VALUES (s.Name, s.DisplayNameFa, s.Application, s.Module, s.ModuleFa, s.Resource, s.ResourceFa);

------------------------------------------------------------
-- 2) نقش‌های سیستمی (اگر نبود بساز)
------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM [identity].Roles WHERE Name = N'Customer')
    INSERT INTO [identity].Roles (Name, Application, IsSystemic, IsActive, CreatedAtUtc, UpdatedAtUtc)
    VALUES (N'Customer', 2, 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM [identity].Roles WHERE Name = N'Visitor')
    INSERT INTO [identity].Roles (Name, Application, IsSystemic, IsActive, CreatedAtUtc, UpdatedAtUtc)
    VALUES (N'Visitor', 3, 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

IF NOT EXISTS (SELECT 1 FROM [identity].Roles WHERE Name = N'Driver')
    INSERT INTO [identity].Roles (Name, Application, IsSystemic, IsActive, CreatedAtUtc, UpdatedAtUtc)
    VALUES (N'Driver', 4, 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

UPDATE [identity].Roles
SET Application = CASE Name
        WHEN N'Customer' THEN 2
        WHEN N'Visitor'  THEN 3
        WHEN N'Driver'   THEN 4
        ELSE Application END,
    IsSystemic = 1,
    IsActive = 1,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE Name IN (N'Customer', N'Visitor', N'Driver');

------------------------------------------------------------
-- 3) اتصال پرمیژن به نقش (فقط اگر هنوز وصل نیست)
------------------------------------------------------------
-- Customer ← همه پرمیژن‌های Application=2 بالا
INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Customer'
  AND p.Name IN (
      N'customer-app:access',
      N'customer-catalog:read',
      N'customer-wishlist:write',
      N'customer-pricing:read',
      N'customer-carts:write',
      N'customer-checkout:write',
      N'customer-orders:read',
      N'customer-methods:read',
      N'customer-profile:read',
      N'customer-finance:read',
      N'customer-finance:write',
      N'customer-promotions:read',
      N'customer-assistant:write',
      N'customer-devices:write',
      N'customer-push:write',
      N'customer-consents:write'
  )
  AND NOT EXISTS (
      SELECT 1 FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

-- Visitor (seller): app gate + visits + storefront APIs used while assisting orders
INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Visitor'
  AND p.Name IN (
      N'visitor-app:access',
      N'sales-ai:visits:write',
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

-- Driver
INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
CROSS JOIN [identity].Permissions AS p
WHERE r.Name = N'Driver'
  AND p.Name IN (N'driver-routes')
  AND NOT EXISTS (
      SELECT 1 FROM [identity].RolePermissions AS rp
      WHERE rp.RoleId = r.Id AND rp.PermissionId = p.Id);

------------------------------------------------------------
-- 4) چک نتیجه
------------------------------------------------------------
SELECT r.Name AS RoleName, p.Name AS PermissionName, p.Application
FROM [identity].Roles AS r
INNER JOIN [identity].RolePermissions AS rp ON rp.RoleId = r.Id
INNER JOIN [identity].Permissions AS p ON p.Id = rp.PermissionId
WHERE r.Name IN (N'Customer', N'Visitor', N'Driver')
ORDER BY r.Name, p.Name;
