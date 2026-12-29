# تغییرات دیتابیس شرط تعداد اقلام متفاوت

## جدول

`[engagement].[DiscountTiers]`

ستون‌های جدید:

- `MinDistinctProducts INT NULL`
- `MaxDistinctProducts INT NULL`

`ThresholdFrom` برای پشتیبانی از مبنای None به `decimal(18,6) NULL` تغییر کرد. پله‌های قبلی مقدار قبلی خود را حفظ می‌کنند و ستون‌های جدید برای آن‌ها NULL می‌ماند.

## Migration

نام: `AddDistinctProductBoundsToDiscountTiers`

فایل:

`src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/Database/Migrations/20261229140000_AddDistinctProductBoundsToDiscountTiers.cs`

Migrationهای قبلی حذف یا بازنویسی نشدند. ایندکس جدیدی ساخته نشد و ایندکس موجود تغییر نکرد.

## محدودیت‌ها

- حداقل و حداکثر تعداد اقلام اگر مقدار داشته باشند باید بزرگ‌تر یا مساوی ۱ باشند.
- اگر هر دو مقدار داشته باشند، حداقل نباید از حداکثر بیشتر باشد.
- مبنای None باید حد خرید خالی و حداقل یک حد تعداد اقلام داشته باشد.
- سایر مبناها همچنان `ThresholdFrom` معتبر و بزرگ‌تر از صفر می‌خواهند.

## Down

`Down` محدودیت‌های جدید را برمی‌دارد، ستون‌ها را حذف می‌کند و `ThresholdFrom` را دوباره غیرتهی می‌کند. پله‌های None قبل از Down باید حذف یا تبدیل شوند؛ در غیر این صورت مقدار جایگزین ۱ نوشته می‌شود و تفسیر پله عوض می‌شود.

## اجرا

هیچ تغییری روی Stage یا Production اعمال نشد. اجرای واقعی Migration روی SQL Server آزمایشی در این محیط انجام نشد چون `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` تنظیم نبود.
