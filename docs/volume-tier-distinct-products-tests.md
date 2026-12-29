# تست‌های شرط تعداد اقلام متفاوت

## وضعیت اولیه

- Engagement Unit: ۲۵۱ موفق
- Ordering Unit: ۴۷۸ موفق
- Frontend contract: ۸۴۱ تست، ۸۳۸ موفق، ۳ ردشده

## تست‌های جدید Backend

فایل:

`src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/Discounts/VolumeTierDistinctProductTests.cs`

پوشش:

- جدول حداقل/حداکثر تعداد اقلام
- ردیف تکراری و شناسه خالی
- ترکیب با عدد، کارتن و مبلغ
- مبنای None
- انتخاب پله پایین‌تر وقتی پله بالاتر تنوع کافی ندارد
- عدم تغییر شمارش با افزایش تعداد کالای موجود
- عدم چندبرابر شدن مبلغ ثابت
- حفظ رفتار پله بدون حد سطر
- رد مقادیر نامعتبر
- ثبت تعداد واقعی در Snapshot جایزه

پس از تغییر: Engagement Unit برابر ۲۸۹ موفق.

## تست‌های جدید Frontend

فایل:

`tests/admin-volume-tier-distinct-products.test.mjs`

پوشش پیش‌نویس Admin، رقم فارسی، بسته‌بندی مبنای None، ارسال null هنگام پاک کردن، اعتبارسنجی، و خواندن پیشرفت دوگانه در Customer.

پس از تغییر: ۸۴۸ تست، ۸۴۵ موفق، ۳ ردشده، ۰ ناموفق.

## تست SQL Server

تست‌های یکپارچه Engagement بدون `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` رد می‌شوند. در این محیط این متغیر تنظیم نبود؛ بنابراین Migration، Mapping دپر و ارتقای دیتابیس روی SQL واقعی تأیید نشد.

اسکیمای تست‌های SQL موجود ستون‌های جدید را گرفت تا در صورت تنظیم سرور آزمایشی، بارگذاری پله نشکند.
