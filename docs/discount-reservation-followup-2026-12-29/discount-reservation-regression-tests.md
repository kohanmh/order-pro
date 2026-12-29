<div dir="rtl" lang="fa">

# تست‌های بازگشت رزرو تخفیف — پیگیری

## تست‌های اضافه‌شده در این پیگیری

- شناسه سفارش پایدار برای یک کلید Checkout
- فعال‌سازی دوباره رزرو آزادشده با همان اثرانگشت
- Retry پس از Release روی SQL Server
- لغو هنگام انتظار قفل طرح
- ثبت آمار SQL و شمارش مشتری بارگذاری‌شده
- نگاشت `SchemeChanged` و `CapacityExhausted` به Conflict

## نتیجه اجرا

| مجموعه | اجرا | موفق | ناموفق | ردشده |
|---|---:|---:|---:|---:|
| Engagement.UnitTests | ۲۵۸ | ۲۵۸ | ۰ | ۰ |
| Engagement.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Engagement.ContractTests | ۸ | ۸ | ۰ | ۰ |
| Engagement.IntegrationTests | ۲۵ | ۲۵ | ۰ | ۰ |
| Ordering.UnitTests | ۴۷۸ | ۴۷۸ | ۰ | ۰ |
| Ordering.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Ordering.ContractTests | ۲۴ | ۲۴ | ۰ | ۰ |
| Ordering.IntegrationTests | ۱۳۷ | ۱۳۷ | ۰ | ۰ |
| Catalog.UnitTests | ۱۳۰ | ۱۳۰ | ۰ | ۰ |
| Catalog.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Catalog.ContractTests | ۹ | ۹ | ۰ | ۰ |
| Catalog.IntegrationTests | ۱۶ | ۱۶ | ۰ | ۰ |
| Customers.UnitTests | ۱۰۶ | ۱۰۶ | ۰ | ۰ |
| Customers.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Customers.ContractTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Customers.IntegrationTests | ۲۴ | ۱۱ | ۰ | ۱۳ |
| Pricing.UnitTests | ۴۴ | ۴۴ | ۰ | ۰ |
| Pricing.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Pricing.ContractTests | ۳ | ۳ | ۰ | ۰ |
| Pricing.IntegrationTests | ۱۵ | ۱۴ | ۰ | ۱ |
| Inventory.UnitTests | ۶۶ | ۶۶ | ۰ | ۰ |
| Inventory.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Inventory.ContractTests | ۴ | ۴ | ۰ | ۰ |
| Inventory.IntegrationTests | ۳ | ۳ | ۰ | ۰ |
| Finance.UnitTests | ۱۳۹ | ۱۳۹ | ۰ | ۰ |
| Finance.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Finance.ContractTests | ۹ | ۹ | ۰ | ۰ |
| Finance.IntegrationTests | ۷ | ۷ | ۰ | ۰ |
| Assistant.UnitTests | ۶۰۰ | ۶۰۰ | ۰ | ۰ |
| Assistant.ArchitectureTests | ۲ | ۲ | ۰ | ۰ |
| Assistant.ContractTests | ۲ | ۲ | ۰ | ۰ |
| Assistant.IntegrationTests | ۲ | ۲ | ۰ | ۰ |
| FieldSales.UnitTests | ۱۹۶ | ۱۹۶ | ۰ | ۰ |
| FieldSales.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| FieldSales.ContractTests | ۵ | ۵ | ۰ | ۰ |
| FieldSales.IntegrationTests | ۴ | ۳ | ۰ | ۱ |
| Identity.UnitTests | ۶۳ | ۶۳ | ۰ | ۰ |
| Identity.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Identity.ContractTests | ۲ | ۲ | ۰ | ۰ |
| Identity.IntegrationTests | ۳۰ | ۳۰ | ۰ | ۰ |
| Notification.UnitTests | ۴۹ | ۴۹ | ۰ | ۰ |
| Notification.ArchitectureTests | ۵ | ۵ | ۰ | ۰ |
| Notification.ContractTests | ۳ | ۳ | ۰ | ۰ |
| Notification.IntegrationTests | ۲ | ۲ | ۰ | ۰ |
| MarketingIntel.UnitTests | ۳۳ | ۳۳ | ۰ | ۰ |
| MarketingIntel.ArchitectureTests | ۲ | ۲ | ۰ | ۰ |
| MarketingIntel.ContractTests | ۲ | ۲ | ۰ | ۰ |
| MarketingIntel.IntegrationTests | ۲ | ۲ | ۰ | ۰ |
| SalesAi.UnitTests | ۵۶ | ۵۶ | ۰ | ۰ |
| SalesAi.ArchitectureTests | ۲ | ۲ | ۰ | ۰ |
| SalesAi.ContractTests | ۲ | ۲ | ۰ | ۰ |
| SalesAi.IntegrationTests | ۲ | ۲ | ۰ | ۰ |
| OrderPro.ArchitectureTests | ۱۸ | ۱۸ | ۰ | ۰ |
| Frontend contract tests | ۸۳۶ | ۸۳۳ | ۰ | ۳ |

ردشدن Customers و Pricing به‌خاطر نبود `ORDERPRO_COVERAGE_QA_SQL` بود. FieldSales به‌خاطر نبود LocalDB رد شد. سه تست فرانت به‌خاطر نبود ریشه بک‌اند و Migration رد شدند.

## پوشش‌نشده

- Checkout کامل چندماژولی با ۲۰ تا ۱۰۰ کاربر هم‌زمان
- مقایسه موتور قدیم و جدید روی همه انواع تخفیف در یک جدول مالی واحد
- ماتریس کامل پله در همین پیگیری؛ تست‌های SQL حجم قبلی جدا پاس شدند
- تغییر مخاطب، جایزه یا پله دقیقاً بین Preview و Checkout در سطح HTTP
- p95 و p99 کل Checkout

</div>