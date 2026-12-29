# تغییرات دیتابیس تخفیف حجمی

## ستون حذف‌شده

جدول: `[engagement].[Discounts]`  
ستون: `QuantityUnit`  
نوع قبلی: `nvarchar(10)` غیرتهی

Migration جدید:

`OrderPro.Service/src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/Database/Migrations/20261229120000_DropDiscountQuantityUnit.cs`

اسکریپت دستی معادل:

`OrderPro.Service/scripts/engagement-20261229120000-DropDiscountQuantityUnit.sql`

`Up` فقط همین ستون را حذف می‌کند. ایندکس جدیدی ساخته نشده و ایندکس موجود تغییر نکرده است. اسکریپت اگر `QuantityUnit` عضو ایندکس باشد متوقف می‌شود.

`Down` ستون را دوباره با مقدار پیش‌فرض `Piece` برمی‌گرداند. داده قبلی واحد سرآیند پس از `Up` قابل بازیابی دقیق نیست.

Migrationهای تاریخی بازنویسی نشده‌اند. فایل ایجاد اولیه همچنان ستون را در تاریخچه دارد.

## Snapshot و Designer

`EngagementDbContextModelSnapshot.cs` دیگر ویژگی `QuantityUnit` ندارد.  
Designer مربوط به Migration جدید نیز این ستون را ندارد.

## اجرا

Migration فقط روی SQL Server آزمایشی مستقل اجرا شد. نصب از شمای قبلی با سرآیند خالی و سپس حذف ستون در `VolumeQuantityUnitDropSqlTests` پوشش داده شد. هیچ تغییری روی Stage یا Production اعمال نشد.

## سازگاری استقرار

نسخه قبلی Backend هنوز `QuantityUnit` را می‌خواند. اگر ستون حذف شود و نسخه قبلی همزمان اجرا شود، خواندن طرح می‌شکند. ترتیب امن:

1. استقرار Backend و Frontend جدید
2. سپس اجرای Migration حذف ستون

بازگشت: ابتدا `Down` برای برگرداندن ستون، سپس بازگشت نسخه قبلی برنامه.

## داده آزمایشی

نگهداری مقدار سرآیند برای داده آزمایشی لازم نبود. طرح حجمی جدید بدون این ستون بارگذاری می‌شود. داده سفارش و سایر انواع تخفیف در این Migration حذف نمی‌شوند.
