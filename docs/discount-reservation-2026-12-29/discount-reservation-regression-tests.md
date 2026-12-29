<div dir="rtl" lang="fa">

# تست‌های بازگشت رزرو تخفیف

## تست‌های جدید

- `DiscountReservationLockTests`: ترتیب پایدار قفل و تفسیر کد `sp_getapplock`
- `DiscountReservationPathTests`: مسیر رزرو دیگر همه طرح‌ها و قفل سراسری را بارگذاری نمی‌کند
- `EngagementDiscountReservationErrorMappingTests`: کد واقعی خطا حفظ می‌شود
- `DiscountReservationConcurrencySqlTests` روی SQL Server یک‌بارمصرف:
  - ۲۰ سفارش مستقل
  - سقف مصرف مشترک
  - ۲۰ درخواست با یک کلید تکرار
  - بارگذاری کاندیدا با ۱۰۰۰ طرح نامرتبط
  - سفارش بدون تخفیف
  - دو طرح مشترک با ترتیب قفل پایدار
  - Commit و Release هم‌زمان
  - Release تکراری
  - زمان بارگذاری کاندیدا برای ۱۰۰، ۱۰۰۰ و ۹۰۰۰ طرح

## نتیجه اجرای ۲۹ دسامبر ۲۰۲۶

| مجموعه | اجرا | موفق | ناموفق | ردشده |
|---|---:|---:|---:|---:|
| Engagement.UnitTests | ۲۵۶ | ۲۵۶ | ۰ | ۰ |
| Engagement.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Engagement.ContractTests | ۸ | ۸ | ۰ | ۰ |
| Engagement.IntegrationTests | ۲۲ | ۲۲ | ۰ | ۰ |
| Ordering.UnitTests | ۴۷۷ | ۴۷۷ | ۰ | ۰ |
| Ordering.ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Ordering.ContractTests | ۲۴ | ۲۴ | ۰ | ۰ |
| Ordering.IntegrationTests | ۱۳۷ | ۱۳۷ | ۰ | ۰ |
| Catalog.UnitTests | ۱۳۰ | ۱۳۰ | ۰ | ۰ |
| Customers.UnitTests | ۱۰۶ | ۱۰۶ | ۰ | ۰ |
| Pricing.UnitTests | ۴۴ | ۴۴ | ۰ | ۰ |
| Inventory.UnitTests | ۶۶ | ۶۶ | ۰ | ۰ |
| Finance.UnitTests | ۱۳۹ | ۱۳۹ | ۰ | ۰ |
| Assistant.UnitTests | ۶۰۰ | ۶۰۰ | ۰ | ۰ |
| FieldSales.UnitTests | ۱۹۶ | ۱۹۶ | ۰ | ۰ |
| Identity.UnitTests | ۶۳ | ۶۳ | ۰ | ۰ |
| Notification.UnitTests | ۴۹ | ۴۹ | ۰ | ۰ |
| MarketingIntel.UnitTests | ۳۳ | ۳۳ | ۰ | ۰ |
| SalesAi.UnitTests | ۵۶ | ۵۶ | ۰ | ۰ |
| Frontend contract tests | ۸۳۶ | ۸۳۳ | ۰ | ۳ |

سه تست فرانت به‌خاطر نبود `ORDERPRO_BACKEND_ROOT` و `ORDERPRO_MIGRATION_ROOT` رد شدند. این ردشدن از قبل در قرارداد تست وجود داشت.

Integration ماژول‌های Catalog، Pricing، Customers، Inventory، Finance، Identity، Notification، MarketingIntel، SalesAi، Assistant و FieldSales در این اجرا اجرا نشد. Architecture و Contract همان ماژول‌ها هم اجرا نشد، به‌جز Engagement و Ordering.

## پوشش‌نشده در این اجرا

- Checkout کامل چندماژولی با ۲۰ تا ۱۰۰ کاربر هم‌زمان
- مقایسه موتور قدیم و جدید روی همه انواع تخفیف در یک جدول مالی
- ماتریس کامل پله عددی، کارتنی و ریالی در همین تغییر؛ تست‌های SQL قبلی حجم و کارتن جداگانه پاس شدند
- تغییر مخاطب، جایزه یا پله دقیقاً بین Preview و Checkout
- قطع ارتباط مشتری وسط انتظار قفل در سطح HTTP

</div>
