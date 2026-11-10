/*
  Systemic roles (no Super User role — use Users.IsSuperuser flag instead).
  ApplicationType: Admin=1, Customer=2, Visitor=3, Driver=4

  Customer permissions are Application=2 and NEVER reuse admin names
  (e.g. products-read / orders-read stay Admin-only).
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRAN;

------------------------------------------------------------
-- 1) Systemic roles
------------------------------------------------------------
MERGE [identity].Roles AS target
USING (VALUES
    (N'Admin',    1, 1, 1),
    (N'Customer', 2, 1, 1),
    (N'Visitor',  3, 1, 1),
    (N'Driver',   4, 1, 1)
) AS source (Name, Application, IsSystemic, IsActive)
ON target.Name = source.Name
WHEN MATCHED THEN
    UPDATE SET
        Application = source.Application,
        IsSystemic = source.IsSystemic,
        IsActive = source.IsActive,
        UpdatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN
    INSERT (Name, Application, IsSystemic, IsActive, CreatedAtUtc, UpdatedAtUtc)
    VALUES (source.Name, source.Application, source.IsSystemic, source.IsActive, SYSUTCDATETIME(), SYSUTCDATETIME());

------------------------------------------------------------
-- 2) Customer / Visitor / Driver permissions
------------------------------------------------------------
MERGE [identity].Permissions AS target
USING (VALUES
    -- ========== Customer app (Application = 2) ==========
    -- Gate
    (N'customer-app:access',       N'ورود و دسترسی اپ مشتری',           2, N'Identity',    N'هویت',       N'App',         N'اپ'),
    -- Catalog: list/search/homepage/brands/categories/detail
    (N'customer-catalog:read',     N'مشاهده کاتالوگ و محصولات',         2, N'Catalog',     N'کاتالوگ',     N'Catalog',     N'کاتالوگ'),
    -- Wishlist
    (N'customer-wishlist:write',   N'مدیریت علاقه‌مندی',                 2, N'Catalog',     N'کاتالوگ',     N'Wishlist',    N'علاقه‌مندی'),
    -- Pricing quotes / list prices / offers
    (N'customer-pricing:read',     N'مشاهده قیمت و پیشنهاد',             2, N'Pricing',     N'قیمت‌گذاری',  N'Pricing',     N'قیمت'),
    -- Cart
    (N'customer-carts:write',      N'مدیریت سبد خرید',                   2, N'Ordering',    N'سفارش',       N'Carts',       N'سبد'),
    -- Checkout
    (N'customer-checkout:write',   N'ثبت و نهایی‌سازی سفارش',            2, N'Ordering',    N'سفارش',       N'Checkout',    N'تسویه'),
    -- Own orders / history / typical basket
    (N'customer-orders:read',      N'مشاهده سفارش‌های خود',              2, N'Ordering',    N'سفارش',       N'Orders',      N'سفارش‌ها'),
    -- Delivery/payment methods for checkout
    (N'customer-methods:read',     N'مشاهده روش ارسال و پرداخت',         2, N'Ordering',    N'سفارش',       N'Methods',     N'روش‌ها'),
    -- Me / accessible customers & stores / orderable branches
    (N'customer-profile:read',     N'پروفایل مشتری و فروشگاه‌های مجاز',  2, N'Customers',   N'مشتریان',     N'Profile',     N'پروفایل'),
    -- Wallet / credit view
    (N'customer-finance:read',     N'مشاهده کیف‌پول و اعتبار',           2, N'Finance',     N'مالی',        N'Finance',     N'مالی'),
    -- Top-up / receipt upload
    (N'customer-finance:write',    N'شارژ کیف‌پول و رسید',               2, N'Finance',     N'مالی',        N'Finance',     N'مالی'),
    -- Promotions
    (N'customer-promotions:read',  N'مشاهده پروموشن‌ها',                 2, N'Engagement',  N'تعامل',       N'Promotions',  N'پروموشن'),
    -- Assistant chat / memory / checkout assist
    (N'customer-assistant:write',  N'دستیار خرید',                       2, N'Assistant',   N'دستیار',      N'Assistant',   N'دستیار'),
    -- Device trust (list/approve/revoke own devices)
    (N'customer-devices:write',    N'مدیریت دستگاه‌های خود',             2, N'Identity',    N'هویت',        N'Devices',     N'دستگاه'),
    -- Push subscribe
    (N'customer-push:write',       N'اشتراک اعلان پوش',                  2, N'Identity',    N'هویت',        N'Push',        N'پوش'),
    -- Marketing consents
    (N'customer-consents:write',   N'مدیریت رضایت بازاریابی',            2, N'MarketingIntel', N'هوش بازاریابی', N'Consents', N'رضایت'),

    -- ========== Visitor / seller (Application = 3) ==========
    (N'visitor-app:access',        N'ورود و دسترسی حالت فروشنده',       3, N'Identity',    N'هویت',        N'App',         N'اپ'),
    (N'sales-ai:visits:write',     N'ثبت بازدید فروشنده',               3, N'SalesAi',     N'هوش فروش',    N'Visits',      N'بازدید'),

    -- ========== Driver (Application = 4) ==========
    (N'driver-routes',             N'مسیر و تحویل راننده',              4, N'Ordering',    N'سفارش',       N'Driver',      N'راننده')
) AS source (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
ON target.Name = source.Name
WHEN MATCHED THEN
    UPDATE SET
        DisplayNameFa = source.DisplayNameFa,
        Application = source.Application,
        Module = source.Module,
        ModuleFa = source.ModuleFa,
        Resource = source.Resource,
        ResourceFa = source.ResourceFa
WHEN NOT MATCHED THEN
    INSERT (Name, DisplayNameFa, Application, Module, ModuleFa, Resource, ResourceFa)
    VALUES (source.Name, source.DisplayNameFa, source.Application, source.Module, source.ModuleFa, source.Resource, source.ResourceFa);

------------------------------------------------------------
-- 3) Keep ADMIN permission names on Application = 1
------------------------------------------------------------
UPDATE p
SET Application = 1
FROM [identity].Permissions AS p
WHERE p.Name IN (
    N'users-read', N'users-update', N'runtime-settings-read', N'runtime-settings-manage',
    N'brands-read', N'brands-create', N'brands-update', N'brands-delete',
    N'categories-read', N'categories-create', N'categories-update', N'categories-delete',
    N'tax-rates-read', N'tax-rates-create', N'tax-rates-update', N'tax-rates-delete',
    N'homepage-sections-read', N'homepage-sections-create', N'homepage-sections-update', N'homepage-sections-delete',
    N'product-images-read', N'product-images-create', N'product-images-update', N'product-images-delete',
    N'wishlist-read', N'wishlist-delete',
    N'catalog-media-upload', N'catalog-maintenance',
    N'products-read', N'products-create', N'products-update', N'products-delete', N'products-import', N'products-export',
    N'customers-read', N'customers-manage', N'customers-credit', N'customers-access',
    N'customers-geography', N'customers-master-data', N'customers-import', N'customers-export',
    N'vendors-read', N'vendors-create', N'vendors-update', N'vendors-delete', N'vendors-import', N'vendors-export',
    N'vendor-branches-read', N'vendor-branches-create', N'vendor-branches-update', N'vendor-branches-delete',
    N'vendor-branches-import', N'vendor-branches-export',
    N'vendor-products-read', N'vendor-products-create', N'vendor-products-update', N'vendor-products-delete',
    N'vendor-products-import', N'vendor-products-export',
    N'vendor-prices-read', N'vendor-prices-create', N'vendor-prices-update', N'vendor-prices-delete',
    N'orders-read', N'orders-transition', N'routes-manage', N'shipments-manage',
    N'returns-manage', N'settlements-manage', N'ordering-settings', N'ordering-admin',
    N'warehouses:read', N'inventory:write',
    N'invoices:read', N'finance:write', N'finance-payments:write', N'finance-reversals:write',
    N'finance-credits:write', N'finance-wallets:write', N'finance-topups:review',
    N'finance-credit-notes:write', N'finance-reconciliation:read', N'finance-reconciliation:write',
    N'sales-routes:read', N'fieldsales:read', N'fieldsales:write',
    N'engagement-read', N'engagement-manage', N'engagement-archive', N'engagement-push-send',
    N'engagement-import', N'engagement-export', N'discounts-read',
    N'notification-send', N'notification-deliveries-read',
    N'marketing-intel-read', N'marketing-intel-campaigns-manage', N'marketing-intel-campaigns-approve',
    N'marketing-intel-segments-run', N'marketing-intel-segments-export',
    N'marketing-intel-webhooks-manage', N'marketing-intel-kill-switch',
    N'assistant-audit-read', N'assistant-memory-manage', N'assistant-conversation-close',
    N'sales-ai:read', N'sales-ai:write', N'sales-ai:offers:approve'
);

------------------------------------------------------------
-- 4) Rebind systemic RolePermissions (same Application only)
------------------------------------------------------------
DELETE rp
FROM [identity].RolePermissions AS rp
INNER JOIN [identity].Roles AS r ON r.Id = rp.RoleId
WHERE r.Name IN (N'Admin', N'Customer', N'Visitor', N'Driver')
  AND r.IsSystemic = 1;

INSERT INTO [identity].RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM [identity].Roles AS r
INNER JOIN [identity].Permissions AS p ON p.Application = r.Application
WHERE r.Name IN (N'Admin', N'Customer', N'Visitor', N'Driver')
  AND r.IsSystemic = 1
  AND r.IsActive = 1;

COMMIT;

------------------------------------------------------------
-- Verification: Customer permissions
------------------------------------------------------------
SELECT p.Name, p.DisplayNameFa, p.Module, p.Resource
FROM [identity].Roles AS r
INNER JOIN [identity].RolePermissions AS rp ON rp.RoleId = r.Id
INNER JOIN [identity].Permissions AS p ON p.Id = rp.PermissionId
WHERE r.Name = N'Customer'
ORDER BY p.Module, p.Name;
