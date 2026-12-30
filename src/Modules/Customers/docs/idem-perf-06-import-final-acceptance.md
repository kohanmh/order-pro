# IDEM-PERF-06 — اندازه‌گیری نهایی Import در Customers

## مقایسهٔ کنترل‌شده

خط مبنا نسخهٔ تکی بعد از PERF-05 است. هر نسخه ۱۲۶ نمونه در شش اندازهٔ ۲۰۰، ۲۰۱، ۵۰۰، ۵۰۱، ۱۰۰۰ و ۵۰۰۰ و هفت سناریوی fresh، replay، mixed، conflict، duplicate، partial و archive اجرا کرد. هر ۲۵۲ نمونه وضعیت ذخیره‌شدهٔ مورد انتظار را تأیید کرد. برای fresh و replay در اندازه‌های ۲۰۰ و ۵۰۰۰، هر ترکیب سه مرتبه اجرا شد و هر ۷۲ نمونهٔ تکراری نیز تأیید شد. گیت جداگانهٔ ۷۲ سناریوی هم‌زمانی بدون deadlock گذشت. ۹ نمونهٔ fresh تکمیلی در اندازه‌های ۱، ۱۹۹ و ۴۹۹ نیز تمام وضعیت‌های مورد انتظار را ثبت کردند.

SQL Server 2022 Developer و پایگاه‌های disposable، build Release و harness یکسان استفاده شد. Import از MediatR و DI تولید اجرا شد و Pricing با داده‌های fixture پاسخ داد. زمان سرویس خارجی در این اعداد لحاظ نشده است. شمار فرمان‌ها از SqlClient می‌آید. CPU و خواندن منطقی از رویدادهای تکمیل RPC/SQL در پنجرهٔ هر نمونه اندازه‌گیری شد. زمان و تخصیص حافظه تحت تأثیر بار میزبان و اجرای آزمون‌های دیگر هستند. دادهٔ قبل/بعد از اجرای کنترل‌شده در CSV آمده است. داده‌های تاریخی PERF-02 تا PERF-05 برای روند کلی نگهداری شده‌اند.

## میانهٔ سه تکرار مستقل برای ۵۰۰۰ آیتم

| عملیات | سناریو | آیتم/ثانیه قبل → بعد | کل فرمان SQL قبل → بعد | Logical reads قبل → بعد | CPU SQL، ms قبل → بعد |
|---|---|---:|---:|---:|---:|
| Customer | fresh | 791 → 1862 | 5375 → 400 | 104844 → 164037 | 1136 → 1231 |
| Customer | replay | 1155 → 7588 | 5100 → 125 | 47141 → 82139 | 82 → 141 |
| Store | fresh | 773 → 1890 | 5400 → 425 | 126279 → 176276 | 1001 → 1199 |
| Store | replay | 1202 → 6772 | 5125 → 150 | 47089 → 77253 | 85 → 236 |
| VendorBranch | fresh | 1081 → 3093 | 5255 → 265 | 128360 → 194892 | 47 → 307 |
| VendorBranch | replay | 1188 → 10859 | 5015 → 25 | 72527 → 88907 | 74 → 166 |

برای fresh، فرمان‌های رزرو از ۵۰۰۰ به ۲۵ / ۲۵ / ۱۰ رسید. رشد خواندن منطقی و CPU در SQL هزینهٔ قابل مشاهدهٔ کاهش رفت‌وبرگشت است. طرح اجرا، پردازش ورودی و sort و کار روی جدول موقت را نشان می‌دهد. نمونه‌ها فشار روی SQL تولید را اندازه‌گیری نمی‌کنند. عدد حافظه در CSV مجموع تخصیص‌های process از دید GC است.

## شواهد

- [مقایسهٔ ۲۵۲ نمونه و ۹ نمونهٔ مرزی](idem-perf-03-batch-reservation-results.csv)
- [مقایسهٔ ۷۲ نمونهٔ تکراری](idem-perf-06-import-representative-results.csv)
- [گیت هم‌زمانی و شمارنده‌های SQL](idem-perf-03-batch-reservation-concurrency.csv)
- [طرح اجرای واقعی SQL](idem-perf-03-batch-reservation-actual-plan.xml)
- [معماری و جزئیات اعتبارسنجی](idem-perf-03-batch-reservation.md)


## اعتبارسنجی کد

Build راهکار در Debug و build هدف Integration در Release هر دو با صفر خطا و هشدار کامل شدند. Customers Unit با ۳۳۸ تست، Architecture با ۲۲۶ تست و Contract با ۲۹ تست پاس شدند. اجرای متمرکز روی SQL Server ایزوله ۲۷ تست و تست جداگانهٔ استفادهٔ مجدد از executor در دو ماژول آزمایشی ۱ تست پاس داشت. آزمون‌های SQL شامل رقابت scalar و batch با payload یکسان و متفاوت، اصلاح alias پس از رد آیتم اول، عبور alias از مرز ۵۰۰ آیتم، و rollback داده، رسید و Outbox آزمایشی بودند.

پایگاه‌های benchmark در پایان هر اجرا به صفر رسیدند. تمام اجراهای benchmark شامل کنترل، candidate، گیت هم‌زمانی، دو مجموعه تکرار و سناریوهای مرزی، صفر رخداد و buffer افتاده در Extended Events ثبت کردند.

## نتیجهٔ پذیرش

- IDEM-PERF-03: PASS. گیت رزرو گروهی و گیت ۷۲ سناریوی هم‌زمانی برقرار است.
- IDEM-PERF-06: PASS در اجرای تفکیک‌شده. از ۲۴۲ مورد Integration، ۲۲۹ مورد در پروفایل SQL Server و RabbitMQ با پورت ثابت، ۱۲ مورد بازیابی با LocalDB و RabbitMQ ایزوله، و benchmark به‌صورت opt-in اجرا شدند. هیچ مورد لازم در تجمیع نهایی شکست‌خورده یا Skip باقی نماند. با ۳۳۸ Unit، ۲۲۶ Architecture و ۲۹ Contract مجموع موارد Customers برابر ۸۳۵ است. تست reuse در Architecture راهکار جداگانه شمارش شده است.
- اجرای کامل اولیه ۲۱۰ پاس، ۲۸ شکست و ۴ Skip داشت. چند سناریوی بازیابی LocalDB می‌خواستند و نگاشت پورت پویا بعد از restart تغییر کرد. اجرای پایگاه SQL با پورت پایدار ۲۰۹ پاس و ۲۰ خطای ساخت DispatchProxy ثبت کرد. همهٔ ۲۰ مورد پس از اصلاح fixture با صفر شکست و صفر Skip پاس شدند. تست transient «during-business» نیز در اجرای جداگانه روی هر دو نسخه پاس شد.
- SQL Server هر اجرا در پایان صفر پایگاه کاربر گزارش کرد. کانتینرهای اختصاصی و LocalDBهای ساخته‌شده حذف شدند.

## تکمیل پذیرش پس از بازبینی مستقل

سه مورد SQL برای رد نخستین آیتم و ثبت اصلاح آن پس از مرز فیزیکی ۵۰۰ یا مرز تراکنش کسب‌وکار ۲۰۰ اضافه و اجرا شد. مجموع پوشش تأییدشدهٔ Integration از ۲۴۲ به **۲۴۵** و شمار کل Customers از ۸۳۵ به **۸۳۸** رسید. این شمارش، پذیرش تفکیک‌شدهٔ قبلی و سه مورد جدید را جمع می‌کند. در بازاجرای متمرکز PERF-03، هر ۱۰ تست پاس شد و صفر شکست و Skip ثبت شد. بیلد Debug راهکار صفر خطا و هشدار داشت. پایگاه‌های موقت و کانتینر SQL پاک شدند.

این تکمیل فقط کد تست و شواهد را تغییر داد. نتایج ۴۰۵ نمونهٔ عملکرد و هم‌زمانی از اجرای قبلی معتبرند. [جزئیات تست‌های مرزی](idem-perf-03-batch-reservation.md#تکمیل-پوشش-مرز-batch-و-chunk)


## Independent technical lead verification — PASS (2026-12-30)

Reviewed the actual `fix/agents` working tree at HEAD `13a3d77e` and all 405 raw CSV rows. Separately verified the 72 concurrency rows and zero deadlocks/failed requests, the 5000-item distinct fresh reservation budgets (25/25/10), median throughput from three matched repeats (791→1862, 773→1890, 1081→3093 items/s), actual SQL collation and OUTPUT ownership, owning transaction/retry, and the unchanged import callbacks. Required boundary coverage was returned for completion: SQL indices 499→500 and both Customers/Stores business chunks 199→200, followed by independent state readback and replay. No production change was needed in that follow-up.

Independently ran the complete Release solution build (0 errors, 0 warnings), 15 real-SQL focused Customers regressions (Perf03, Perf05 and application lock), plus 1 independent module architecture/SQL test. All 16 passed, 0 failed, 0 skipped; disposable SQL Server reported zero remaining user databases; its own container was stopped. Independent results repeat existing acceptance cases and are not added to the 838 distinct Customers test count. Evidence: `%TEMP%/OrderPro-Idem-DotIndependent-b51b5cc1d8184ce4a6ca3ed07cbe8987` (build.log, sql.log, independent.log, cleanup.log).

PASS for the Customers pilot and sequential migration of the shared Idempotency infrastructure. CPU/logical reads grew in the measured SQL workloads; do not infer production capacity or cost from local isolated tests. No other module migration, commit, push or deployment performed. Wait for the owner's next module choice.
