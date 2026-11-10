# وضعیت آخرین نسخه Backend/Frontend

تاریخ اجرا: 2026-11-09

## شناسایی نسخه

- Backend branch: `test-develop`
- Backend commit: `83aae6bf` (`origin/develop`)
- Frontend branch: `develop`
- Frontend commit: `8d2175c3` (`origin/develop`)
- محیط اجرا: Local QA/Development؛ `OrderProDb` طبق تأیید مالک محیط کاملاً غیرProduction است.

## Backend regression

- نتیجه: `FAIL`
- ۵۱ پروژه تست SalesAi: ۵۰ موفق، ۱ ناموفق.
- تست ناموفق: `PersonalizedOfferLifecycleTests.Apply_is_idempotency_safe_at_domain_boundary`.
- علت دقیق: تست انتظار دارد اجرای دوم `Apply` شکست بخورد، اما منطق فعلی Domain اجرای تکراری را موفق (`Success`) و idempotent برمی‌گرداند.
- سایر پروژه‌ها در همین اجرا Exit Code 0 داشتند.

## Stage/QA

- PASS: قابلیت‌های Catalog/Pricing/Engagement/MarketingIntel، Assistant E2E، Core Cart→Checkout→Order.
- FAIL: Health 503، Assistant quality، Security/AuthZ، Notification، Offer-to-Cart، Role/Scope، FieldSales/Driver و سایر Gateهای وابسته.
- Security با Token واقعی QA: ناشناس و توکن خراب Pass؛ Customer به Driver و Finance Admin دسترسی HTTP 200 گرفت؛ Admin نیز روی Finance Admin، HTTP 403 گرفت.

## Frontend

- ۳۸۰ Pass، ۳ Fail، ۲ Skip از ۳۸۵ تست.
- Failها: Frontend catalog، layout viewport، و غیرفعال‌سازی Vendor غیرفعال.
- در این اختلاف، Backend permission `driver-routes` را دارد اما Frontend catalog آن را ندارد.

## Fixture

- Fixture جدید: `qa-fixtures-20261109083808.json`
- ۳۵ Entity QA ایجاد شد، ۰ خطا.

## نتیجه نهایی

وضعیت کلی: `NOT READY`.

قبل از سبزشدن کامل باید تصمیم مشخصی برای idempotency Offer گرفته شود، مجوزهای Role/Scope اصلاح و تست شوند، Health و Notification بررسی شوند، و سه شکست Frontend رفع شوند.
