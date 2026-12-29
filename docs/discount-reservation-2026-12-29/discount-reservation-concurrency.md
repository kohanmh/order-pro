<div dir="rtl" lang="fa">

# کنترل هم‌زمانی رزرو تخفیف

## قفل قبلی

منبع ثابت `engagement-discount-reserve` همه Checkoutهای دیتابیس را پشت یک قفل Exclusive می‌گذاشت. مهلت ۴۰۰۰ میلی‌ثانیه بود. مالک قفل تراکنش بود.

این متد هنوز برای سازگاری کامپایل باقی است، ولی مسیر رزرو و Commit/Release دیگر آن را صدا نمی‌زند.

## قفل جدید

| منبع | کلید |
|---|---|
| رزرو یک سفارش | `engagement:reservation:{orderId}` |
| سهمیه یک طرح | `engagement:discount:{discountId}` |

فقط طرح‌هایی قفل می‌شوند که در Quote اعمال شده‌اند. سفارش بدون تخفیف فقط قفل همان سفارش را می‌گیرد. ترتیب همیشه ابتدا رزرو سفارش و سپس شناسه طرح‌ها به‌صورت صعودی است.

`sp_getapplock` با مالکیت تراکنش گرفته می‌شود و با Commit یا Rollback آزاد می‌شود. کدهای بازگشتی جدا تفسیر می‌شوند:

| کد | معنی | خطای دامنه |
|---:|---|---|
| 0 | اعطا بدون انتظار | ادامه |
| 1 | اعطا پس از انتظار | ادامه |
| -1 | Timeout | `Discounts.ReservationTimeout` |
| -2 | لغو | `Discounts.ReservationBusy` |
| -3 | قربانی Deadlock | `Discounts.ConcurrencyConflict` |
| سایر | خطای پارامتر یا اجرا | `Discounts.ReservationBusy` |

## چرا Serializable کنار گذاشته شد

روی LocalDB، ۲۰ سفارش مستقل با طرح‌های جدا زیر Serializable با `Discounts.ConcurrencyConflict` شکست خوردند. پس از قفل منبعی و تراکنش پیش‌فرض، همان ۲۰ سفارش موفق شدند. سهمیه مشترک همچنان با قفل همان `DiscountId` و `RowVersion` هدر طرح کنترل می‌شود.

سطح Isolation سراسری دیتابیس تغییر نکرد. `NOLOCK` استفاده نشد.

## بودجه و سهمیه

جدول `DiscountBudgets` در دامنه Discount وجود ندارد. کنترل واقعی:

- `UsageLimit == 0` یعنی بدون سقف تعداد
- در غیر این صورت `UsageCount + ReservedUsageCount` نباید از سقف بیشتر شود
- `Discount.Reserve` مقدار `ReservedUsageCount` را یکی زیاد می‌کند
- Commit رزرو را به مصرف قطعی تبدیل می‌کند
- Release رزرو را برمی‌گرداند

دو سفارش روی یک طرح پشت قفل همان طرح سریالی می‌شوند. دو سفارش روی طرح‌های جدا قفل مشترک ندارند.

## استقرار هم‌زمان نسخه قدیم و جدید

نسخه قدیم قفل سراسری می‌گیرد و نسخه جدید قفل هر طرح را. این دو منبع یکی نیستند. استقرار غلتان می‌تواند کنترل سهمیه مشترک را از دست بدهد.

روش امن:

1. ورودی نوشتن Checkout را متوقف کنید.
2. درخواست‌های جاری را تخلیه کنید.
3. همه نمونه‌ها را با یک نسخه مستقر کنید.
4. ورودی را دوباره باز کنید.

بازگشت: همان توقف نوشتن، تخلیه، و استقرار بیلد قبلی. این تغییر Schema ندارد.

## کوئری فقط‌خواندنی تشخیص Blocking

این دستورها فقط می‌خوانند. `KILL` یا تغییر تنظیمات در آن‌ها نیست.

<pre dir="rtl" style="text-align:right; white-space:pre-wrap">
SELECT
    r.session_id,
    r.status,
    r.command,
    r.wait_type,
    r.wait_time,
    r.blocking_session_id,
    t.transaction_id,
    t.name
FROM sys.dm_exec_requests AS r
LEFT JOIN sys.dm_tran_session_transactions AS st
    ON st.session_id = r.session_id
LEFT JOIN sys.dm_tran_active_transactions AS t
    ON t.transaction_id = st.transaction_id
WHERE r.session_id &lt;&gt; @@SPID;

SELECT
    wt.session_id,
    wt.wait_type,
    wt.wait_duration_ms,
    wt.blocking_session_id,
    wt.resource_description
FROM sys.dm_os_waiting_tasks AS wt;

SELECT
    l.request_session_id,
    l.resource_type,
    l.resource_description,
    l.request_mode,
    l.request_status
FROM sys.dm_tran_locks AS l
WHERE l.resource_type = N'APPLICATION';

SELECT
    s.session_id,
    s.login_name,
    s.host_name,
    s.program_name,
    s.status
FROM sys.dm_exec_sessions AS s
WHERE s.is_user_process = 1;
</pre>

</div>
