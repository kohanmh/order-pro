<div dir="rtl" lang="fa">

# کنترل هم‌زمانی رزرو تخفیف — پیگیری

## قفل

قفل سراسری قبلی در مسیر رزرو استفاده نمی‌شود. متد `TryLockDiscountReservationsAsync` برای سازگاری باقی است. مسیر رزرو، Commit و Release قفل منبعی می‌گیرند:

- `engagement:reservation:{orderId}`
- `engagement:discount:{discountId}` با ترتیب صعودی شناسه

مالک قفل تراکنش است. مهلت همان ۴۰۰۰ میلی‌ثانیه مانده و برای پنهان کردن کندی زیاد نشده است.

دو سفارش مستقل روی طرح‌های جدا قفل مشترک ندارند. دو سفارش روی یک طرح پشت قفل همان طرح سریالی می‌شوند.

## سهمیه

جدول بودجه جدا در دامنه Discount نیست. کنترل واقعی `UsageLimit` و `MaximumDiscountedQuantity` روی هدر طرح است. `Discount.Reserve` مقدار `ReservedUsageCount` را زیاد می‌کند. سقف مشتری جدا در دامنه وجود ندارد.

تست SQL با سقف ۱۰ و ۲۰ درخواست هم‌زمان دقیقاً ۱۰ رزرو موفق ثبت کرد و `ReservedUsageCount` برابر ۱۰ ماند.

## تکرار و آزادسازی

`OrderId` از کاربر، سبد و کلید تکرار ساخته می‌شود. Retry همان سفارش و همان کلید رزرو را استفاده می‌کند. رزرو آزادشده با همان اثرانگشت دوباره فعال می‌شود و سهمیه دوباره گرفته می‌شود. تست SQL این مسیر را با سقف ۱ تأیید کرد.

لغو هنگام انتظار قفل طرح هیچ ردیف رزرو و هیچ افزایش سهمیه باقی نگذاشت.

## استقرار

نسخه قدیم قفل سراسری و نسخه جدید قفل طرح منبع یکسانی ندارند. استقرار غلتان هم‌زمان روی نوشتن Checkout امن نیست. باید نوشتن Checkout متوقف، درخواست‌های جاری تخلیه، و همه نمونه‌ها با یک نسخه مستقر شوند. این تغییر Schema ندارد.

## کوئری فقط‌خواندنی تشخیص Blocking

<pre dir="rtl" style="text-align:right; white-space:pre-wrap">
SELECT r.session_id, r.status, r.command, r.wait_type, r.wait_time, r.blocking_session_id
FROM sys.dm_exec_requests AS r
WHERE r.session_id &lt;&gt; @@SPID;

SELECT wt.session_id, wt.wait_type, wt.wait_duration_ms, wt.blocking_session_id, wt.resource_description
FROM sys.dm_os_waiting_tasks AS wt;

SELECT l.request_session_id, l.resource_type, l.resource_description, l.request_mode, l.request_status
FROM sys.dm_tran_locks AS l
WHERE l.resource_type = N'APPLICATION';

SELECT s.session_id, s.login_name, s.host_name, s.program_name, s.status
FROM sys.dm_exec_sessions AS s
WHERE s.is_user_process = 1;

SELECT t.transaction_id, t.name, t.transaction_begin_time, t.transaction_state
FROM sys.dm_tran_active_transactions AS t;
</pre>

هیچ دستور `KILL` یا تغییر تنظیمات در این راهنما نیست.

</div>