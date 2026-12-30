# IDEM-FINAL-01A — بنچمارک واقعی Import در Customers

**نتیجه: PARTIAL (تشخیص پرفورمنس کامل، پذیرش هم‌زمانی ناموفق).**
تاریخ: ۳۰ دسامبر ۲۰۲۶. شاخه `fix/agents`، HEAD `13a3d77e03c0e1ac1554b23916c192cdfa7db0d2`. هیچ تغییر Production، Migration جدید، تغییر قرارداد، Commit یا Push انجام نشد. پنج تغییر tracked و فایل `idem-final-review.md` موجود قبل از شروع حفظ شدند. Build پایه و نهایی کل Solution در Release هر دو **۰ خطا، ۰ هشدار**؛ Build تاریخی هدفمند نیز ۰/۰.

## خلاصه مدیریتی

- نسخه فعلی: **۵۷۰ اجرای اندازه‌گیری‌شده**، ۵۵۲ معتبر و ۱۸ ناموفق در هم‌زمانی. تمام ۴۹۸ اجرای تک‌درخواست (شامل ۱۲۰ تکرار اضافه برای کالیبراسیون) موفق بودند. تمام ۶۳ اجرای ۵۰۰۰ آیتم با سه تکرار پاس شدند. از ۷۲ سناریوی هم‌زمانی، ۵۴ موفق و ۱۸ ناموفق بودند. موفقیت اجرای xUnit فقط به معنی اجرای Harness است و جای نتیجه هر نمونه را نمی‌گیرد.
- تعداد رفت‌وبرگشت SQL در Import تازه ۵۰۰۰تایی: Customers **۵۴۰۰**، Stores **۵۴۲۵**، Vendor Branch برای یک Store **۱۰۲۴۶** و برای ۵۰۰۰ Store **۱۵۲۴۵**.
- Replay ردیف جدید نمی‌نویسد و Pricing را دوباره فراخوانی نمی‌کند، ولی Reserve مستقل، و در Vendor ابتدا Inspect مستقل، همچنان برقرار است. تکرار DetectChanges در مسیر Replay واقعاً اندازه‌گیری شد.
- در بار ۱۰۰۰ هم‌زمان، ۱۲/۳۶ سناریو با شکست درخواست مواجه شدند؛ ۱۰۳ deadlock در شمارنده SQL Server ثبت شد. ۷۳ گراف واقعی قابل بازیابی از system_health نشان‌دهنده قفل بازه‌ای روی کلیدهای جداول کسب‌وکار و ایندکس رسید است. جلوگیری از شکست درخواست تحت بار باید قبل از افزایش Parallelism اولویت داشته باشد.

## ۱. شرایط اجرا

SQL Server 2022 Developer روی Linux Docker، CU27، نسخه 16.0.4295.3؛ .NET SDK 10.0.400، Release net10.0، Intel Core i7-12700K با ۲۰ پردازنده منطقی و 34,088,599,552 بایت RAM میزبان. SQL Server ۲۰ CPU و 12,994,560 KiB حافظه گزارش کرد. روی پایگاه‌های کالیبراسیون/بار ۵۰۰۰ و تاریخی: compatibility 160، recovery FULL، snapshot isolation OFF، RCSI ON؛ ۱۷ Migration واقعی اعمال شد و pending migration صفر بود. تراکنش‌های صریح Import فعلی Serializable باقی ماندند.

Harness فقط در کانتینر SQL اختصاصی با پورت loopback متغیر و رمز مصنوعی اجرا شد؛ از DI واقعی Customers Bootstrapper، MediatR/Validator، Repository، EfTransactionExecutor، UnitOfWork و GenericBusinessIdempotency استفاده شد. Pricing از PublicApi مصنوعی قطعی با شمارنده، از طریق adapter واقعی و با هویت آزمایشی authenticated استفاده کرد؛ هیچ HTTP یا RabbitMQ اجرا نشد. هر اندازه/عملیات یک دیتابیس مهاجرت‌یافته مستقل داشت؛ داده‌های مصنوعی قبل از نمونه حذف یا آماده شدند، JIT و مدل و pool با یک درخواست واقعی گرم شدند. آماده‌سازی، Queryهای مشاهده‌گر و حذف داده خارج از زمان اندازه‌گیری بودند؛ warm-up اختصاصی همه اندازه‌ها یا پاک کردن buffer cache انجام نشد. این عدد ظرفیت Production نیست.

ماتریس: ۱، ۱۰۰، ۲۰۰، ۲۰۱، ۱۰۰۰ و ۵۰۰۰، برای هر سه عملیات؛ fresh/replay/mixed/conflict/duplicate/partial، برای Vendor همچنین distinct-store/archive/archiveMixed. در اندازه ۱ درصد خطا و تعداد duplicate به‌ناچار صفر است؛ در اندازه فرد از floor(N/2) برای بخش Replay/Archive استفاده شد. محدودیت MaxItems=5000 از validator واقعی گذشت. سه تکرار مستقل برای هر سناریوی اصلی، و برای ۲۰۰ تازه و Replay هر Handler ۲۰ نمونه اضافه. هم‌زمانی ۱/۲/۴ برای ۲۰۰/۱۰۰۰ و چهار الگوی independent/identical/conflicting/overlap، هر ترکیب یک نمونه تشخیصی، نه ادعای percentile.

## ۲. نتیجه بار ۵۰۰۰ آیتم

مقادیر زیر از نمونه میانی بر اساس زمان اجرا از سه نمونه معتبر گرفته شده‌اند؛ ستون‌ها مربوط به همان نمونه‌اند.

| Handler / سناریو | زمان (ثانیه) | آیتم/ثانیه | Roundtrip کلاینت | Inspect / Reserve | تراکنش | Logical reads | تخصیص مدیریت‌شده GiB |
|---|---:|---:|---:|---:|---:|---:|---:|
| Customers تازه | 7.20 | 694.2 | 5400 | 0 / 5000 | 25 | 105823 | 0.32 |
| Customers Replay | 6.06 | 825.1 | 5125 | 0 / 5000 | 25 | 47137 | 2.12 |
| Stores تازه | 7.19 | 695.5 | 5425 | 0 / 5000 | 25 | 125487 | 0.31 |
| Stores Replay | 6.06 | 825.7 | 5150 | 0 / 5000 | 25 | 47085 | 1.87 |
| Vendor تازه، یک Store | 7.94 | 630.0 | 10246 | 5000 / 5000 | 1 | 145890 | 0.29 |
| Vendor Replay | 14.00 | 357.2 | 10006 | 5000 / 5000 | 1 | 70623 | 12.34 |
| Vendor تازه، Storeهای متمایز | 16.79 | 297.8 | 15245 | 5000 / 5000 | 1 | 595984 | 0.37 |

تخصیص مدیریت‌شده مجموع بایت تخصیص‌یافته در فرایند در طول نمونه است؛ **۱۲٫۳۴ GiB حافظه مقیم یا peak RAM نیست**. اعداد شامل سربار instrumentation نیز هستند. برای Vendor در Replay، تراکنش میانی ۱۰٫۱۹ ثانیه در برابر ۴٫۳۸ ثانیه Fresh؛ در distinct-store حدود ۱۳٫۲۸ ثانیه. در بار تک‌درخواست lock wait نمونه‌های بالا صفر بود. در SQL، bytes نوشته‌شده فایل log برای Customers تازه حدود ۶٫۵۲ MiB، Replay حدود ۰٫۱۸ MiB؛ Vendor تازه حدود ۹٫۵۶ MiB و Replay حدود ۰٫۰۵ MiB. این physical log I/O است، نه تعداد دقیق log recordهای منطقی تراکنش. Peak tracked برای Customer/Store تازه حداکثر ۴۰۰ و Replay ۲۰۰؛ برای Vendor تازه ۱۰٬۰۰۰ و Replay ۵٬۰۰۰، چون کل درخواست یک تراکنش است.

### زمان مسیر Store مشترک (inclusive، نه سربار خالص)

| ۵۰۰۰ آیتم | Fresh: زمان Inspect/Reserve/Complete/Release | Replay: زمان مسیر Store | DetectChanges در Replay (تعداد / ms) |
|---|---:|---:|---:|
| Customers | 4499 ms | 5536 ms | 5150 / 1229 |
| Stores | 4180 ms | 5495 ms | 5150 / 1196 |
| Vendor | 7270 ms | 13829 ms | 5006 / 5519 |

این اعداد زمان کل مسیر shared Store همراه SQL و پردازش EF هستند و با SQL duration یا DetectChanges هم‌پوشانی دارند؛ جمع کردن آن‌ها یا نامیدن سهم آن به عنوان «هزینه خالص abstraction» صحیح نیست.

## ۳. مقایسه تاریخی Fresh در checkout جداگانه

Commit قبل از IDEM-04: `23c5d8dc313fabff4886a5fd87ef2ab37c869b17`. مدل و ۱۷ Migration، سخت‌افزار، نسخه SQL، fake Pricing و synthetic fresh payload سازگار بودند. نسخه قبل هیچ رسید per-item ایجاد نمی‌کرد و مسیر read/write آن همان Serializable transaction جدید را نداشت. تنها **Fresh** قابل مقایسه از نظر بار کسب‌وکار (۲۰۰ ردیف جدید معتبر) بود؛ replay/conflict یا تضمین هم‌زمانی مقایسه نشدند. Harness تاریخی فقط در checkout جداگانه با انتظار صفر receipt تطبیق داده شد، بدون تغییر کد Production نسخه تاریخی یا فعلی. سه اجرای تاریخی هر Handler (۹/۹) گذشت؛ پس از اجرا checkout حذف شد.

| ۲۰۰ آیتم تازه | قبل، median ms (n=3) | فعلی، median ms (n=20) | Roundtrip قبل → فعلی | تغییر زمان end-to-end |
|---|---:|---:|---:|---:|
| Customers | 98.24 | 248.80 | 10 → 216 | +153% |
| Stores | 105.83 | 235.00 | 11 → 217 | +122% |
| Vendor Branch | 42.31 | 368.70 | 11 → 417 | +771% |

این مقایسه جفت‌شده/alternating نیست و تفاوت **ترکیب تضمین جدید، تراکنش، ثبت رسید و اجرای shared Store** را نشان می‌دهد، نه هزینه خالص GenericBusinessIdempotency. نسخه تاریخی در ۲۰۰ ردیف، هر سه مسیر صفر رسید ثبت کردند؛ جایگزین قابل استفاده برای تضمین فعلی نیست.

### تکرار بیشتر: ۲۰ نمونه مستقل برای هر مسیر ۲۰۰ آیتم

| Handler | Fresh p50 / p95 مشاهده‌شده (ms) | Replay p50 / p95 مشاهده‌شده (ms) | Roundtrip Fresh / Replay |
|---|---:|---:|---:|
| Customers | 248.8 / 375.2 | 279.7 / 847.7 | 216 / 205 |
| Stores | 235.0 / 269.2 | 264.6 / 302.0 | 217 / 206 |
| Vendor | 368.7 / 433.4 | 364.2 / 474.7 | 417 / 406 |

p95 نزدیک‌ترین رتبه نمونه‌هاست (۱۹ام از ۲۰) و برآورد tail با اطمینان محدود است. برای n=3 جدول‌ها median ارائه می‌کنند؛ P99 معتبر ادعا نشده است.

## ۴. تحلیل گلوگاه‌ها و تسک‌های پیشنهادی

| اولویت | یافته و محل | شواهد / اثر | پیشنهاد مرحله بعد (بدون تغییر در این تسک) | ریسک سازگاری |
|---|---|---|---|---|
| P0 | Deadlock در تراکنش Serializable، `EfTransactionExecutor.ExecuteOnceAsync` و bulk lookupهای CommandRepository | ۱۸/۷۲ سناریوی هم‌زمانی ناموفق؛ در ۱۰۰۰، ۱۰۳ deadlock و ۲۳ failed request مشاهده شد. ۷۳ گراف system_health، قفل‌های PK_Customers / PK_Stores / PK_StoreVendorBranches و IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey را نشان دادند. | IDEM-PERF-01: بررسی plan و ترتیب acquiring قفل‌ها، منابع عادی و همپوشان با اجرای کنترل‌شده؛ حفظ Serializable، transaction boundary و retry semantics، صفر درخواست شکست‌خورده پیش‌شرط Parallelism بالاتر. | بالا؛ weaker isolation یا retry بی‌حد پذیرفته نیست. |
| P1 | Reserve مستقل هر item، `ModuleIdempotencyStore.ReserveCoreAsync` (خط 129) و `GenericBusinessIdempotency` (خط 274) | ۵۰۰۰ Reserve و ۵۴۰۰–۵۴۲۵ roundtrip برای Customer/Store جدید؛ ۵۱۲۵–۵۱۵۰ در Replay. در Vendor تازه ۵۰۰۰ Inspect + ۵۰۰۰ Reserve. | IDEM-PERF-02: ابتدا benchmark یک رزرو set-based با request ordering و همان قفل/SQL collation، گارد مالکیت، fingerprint و release؛ بدون دور زدن reservation و بدون تغییر قرارداد. | بالا؛ partial success، alias/duplicate، retry و concurrent conflict. |
| P1 | Replay پرهزینه، `ModuleIdempotencyStore.ReserveCoreAsync` خط 170، `DbSet.Local.FirstOrDefault` و EF DetectChanges | ۲۰۰ Replay حدود ۲۰۶ DetectChanges در برابر ۶ تازه؛ ۵۰۰۰ Vendor حدود ۵۰۰۶ DetectChanges و ۵٫۵۲ ثانیه آن، مجموع ۱۲٫۳۴ GiB allocation در برابر ۰٫۲۹ GiB تازه. با حذف mutation ریپلای همچنان کندتر شد. | IDEM-PERF-03: مسیر receipt واقعاً committed و lookup staged در همان تراکنش را متمایز و هزینه Local/DetectChanges را با تست دقیق حذف تکرار بررسی کن. اثبات alias، conflict، ownership و unchanged receipt ضروری است. | متوسط؛ فقط committed record، نه bypass ثبت/رزرو. |
| P1 | Vendor N+1، `ImportStoreVendorBranchesCommandHandler.StageAsync` خطوط 90–92 و `StoreCommandRepository.ListVendorBranchesAsync` خط 126 | ۱۰۰۰ Store متفاوت ۳۰۵۴ در برابر ۲۰۵۵ roundtrip؛ ۵۰۰۰ متفاوت ۱۵۲۴۵ در برابر ۱۰۲۴۶ (+۴۹۹۹). زمان ۱۶٫۷۹ در برابر ۷٫۹۴ ثانیه؛ logical reads ۵۹۵٬۹۸۴ در برابر ۱۴۵٬۸۹۰ (نمونه میانی). | IDEM-PERF-04: بارگذاری گروهی mappingها با یک read به جای یک query برای هر Store، حفظ tenant/resource mapping و ترتیب. | نسبتاً پایین؛ اندازه مجموعه و SQL cardinality باید آزمون شود. |
| P1 | Vendor preflight N+1 و تولید دوباره fingerprint، `ImportStoreVendorBranchesCommandHandler.Handle` خط 36، StageAsync خط 104، `CustomersOperations.Imports.cs` | ۵۰۰۰ Inspect حتی برای Full Replay؛ در مسیر archive-only صفر Inspect، ۵۰۰۰ Reserve و Pricing صفر. تعریف fingerprint در preflight و اجرای stage ساخته می‌شود (source؛ زمان مستقل hash اندازه‌گیری نشد). | IDEM-PERF-05: batch inspection قبل از dependency و reuse definitionهای آماده‌شده در همان درخواست؛ reservation همچنان authoritative. | متوسط؛ collation، old fingerprint، auth و عدم Pricing روی replay. |
| P2 | EF completion و chunk boundaries، `ModuleIdempotencyStore.CompleteVersioned` خط 62، `CustomersBulkImportSession` خط 25 | ۵۰۰۰ completion تازه برای Customer، تقریباً ۱۵۰ completion-batch command و ۲۵ تراکنش؛ هزینه roundtrip کمتر از ۵۰۰۰ Reserve. Vendor یک تراکنش، peak tracked ۱۰٬۰۰۰. | تنها پس از اصلاح reserve/inspect؛ ارزیابی batching completion، transaction memory و شاخص‌های SQL با plan واقعی. حفظ اندازه chunk فعلی (Customer/Store 200)؛ تغییر vendor transaction ممکن است قرارداد partial success را تغییر دهد، نیازمند تصمیم مستقل. | متوسط تا بالا؛ atomicity و boundaries. |

**نتیجه عملی:** بالا بردن تعداد Worker یا chunk به تنهایی پیشنهاد نمی‌شود؛ مسیر فعلی roundtrip-per-item و deadlock تحت بار دارد. ابتدا P0، سپس batching و مسیر Replay را با همان ماتریس A/B بررسی کنید. هیچ توصیه قطعی برای اضافه کردن index بدون plan و اندازه‌گیری هزینه نوشتن ارائه نشده است.

## ۵. صحت و محدودیت‌ها

- در همه ۴۹۸ نمونه تک‌درخواست معتبر: شمارش مستقل SQL برای business rows و رسیدها، صفر incomplete، صفر Outbox جدید، replay/conflict بدون تغییر state و receipt؛ در ۵۰۰۰، ۵۰۰ شکست تجاری از VALIDATION per-item عبور کرد و ۵۰۰ reservation با DELETE آزاد شد، ۴۵۰۰ receipt باقی ماند. Duplicate ۵۰۰۰ با ۴۹۹۸ receipt، ۴۹۹۹ Reserve (یک staged replay و یک replay بین chunkها) تأیید شد. Identity unique index واقعی و شمارش ردیف‌ها حفظ شدند. برای replay/conflict در گروه‌های جدید، SHA-256 از projection مرتب‌شده SQL شامل receipt evidence و rowversion/state مقایسه شد. گروه‌های قبلی checksum تجمیعی + counts و عدم SQL write داشتند (checksum اثبات ریاضی بی‌تصادفی نیست).
- Pricing روی همه fresh معتبر Vendor یک بار؛ روی full replay، conflict و archive-only صفر. در حالت mixed/archiveMixed یک بار. هویت synthetic authenticated و adapter واقعی استفاده شد؛ عدم فراخوانی HTTP/RabbitMQ. آزمون جامع مجدد authorization یا real integration event خارج از همین benchmark انجام نشد؛ از تست‌های قبلی به عنوان شاهد تاریخی، نه اجرای جدید، استفاده شود.
- مستقل در concurrency به معنی business row و idempotency key جدا است؛ بعضی Store/Vendorها والد مشترک دارند. در overlap کلیدهای متفاوت لزوماً نباید یک receipt داشته باشند؛ semantics درخواست متفاوت حفظ شد. نمونه‌های ۲۰۰ ناموفق telemetry جزئی پس از exception ندارند (NA، نه صفر). در ۱۰۰۰ درخواست‌های شکست‌خورده پس از اتمام همه taskها ثبت شده‌اند و zero incomplete بررسی شده؛ برای bulk chunked یک درخواست ناموفق ممکن است chunk قبلی را commit کرده باشد. هیچ «exactly once» کلی برای همه این موارد ادعا نشد.
- CPU/reads/SQL duration از XE rpc_completed/sql_batch_completed روی window زمانی و نام دیتابیس است؛ مقدار CPU بعضی RPCهای کوتاه به دلیل granularity پایین است و معادل کل CPU پروسه SQL نیست. SqlClient ServerRoundtrips از counter provider است؛ XE ممکن است reset connection را جداگانه ثبت کند و کاملاً معادل roundtrip نیست. شمارنده lock/WRITELOG/deadlock در سطح SQL اختصاصی و log-file bytes در سطح database است. Durations summed در هم‌زمانی می‌توانند از wall time بیشتر شوند. تعداد retry دقیق در همه failureها قابل تفکیک نیست؛ شمار تلاش تراکنش و deadlock و failed request جدا ثبت شده‌اند. Peak tracked نسبت به هر scope، نه مجموع scopeها. Peak retained heap و CPU hashing مستقل اندازه‌گیری نشدند.
- اجرای ابتدایی ۲۰۰ Vendor بدون هویت synthetic معتبر، توسط adapter طبق طراحی رد می‌شد؛ ۲۷ نمونه غیرقابل‌مقایسه از گزارش اصلی کنار گذاشته و در اجرای نهایی با DI واقعی authenticated تکرار شد. همچنین استخراج اولیه XE به دلیل QUOTED_IDENTIFIER اصلاح شد. در گروه mid، استخراج XML اولیه کند بود و دستور استخراج جایگزین با materialized XML، CSV کامل ۲۸۸ ردیفی، بدون ردیف صفرگزارش و بدون event drop ایجاد کرد. خود تست‌های business مجدداً اجرا نشدند.
- Instrumentation پیش از ۵۰۰۰/کالیبراسیون شامل subscription عمومی EF بود؛ برای گروه جدید فقط Command/Transaction/DetectChanges انتخاب شد. بنابراین مقایسه scaling میان گروه‌ها approximate است؛ مقایسه تاریخی Fresh ۲۰۰ با کالیبراسیون filtered استفاده می‌شود.

## ۶. فایل‌ها و پاک‌سازی

- Harness: `src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/IdemFinal01AImportBenchmark.cs`.
- Runner / aggregation / tables / usage: `src/Modules/Customers/tests/benchmarks/Run-ImportBenchmark.ps1`، `Summarize-ImportBenchmark.ps1`، `Write-ImportBenchmarkTables.ps1`، `README.md`.
- داده نهایی: `src/Modules/Customers/docs/idem-import-performance-results.csv` (۵۷۰ ردیف، شامل failureها) و `idem-import-performance-historical-fresh.csv` (۹ ردیف).
- Raw local outputs (هر کدام samples.jsonl، sql-metrics.csv، environment.txt، test.log و cleanup-xe.txt):
  - `%TEMP%/OrderPro-ImportBench-Final200-4be7605295004eaa80923a15016395b5`
  - `%TEMP%/OrderPro-ImportBench-Mid-496f627cb8f6407186b69bbfdf9fc684` (همراه deadlock-graphs.xml و sql-metrics-fast.csv)
  - `%TEMP%/OrderPro-ImportBench-LargeSuite-047ddcdf27ca408c9bee1a58a2122260`، پوشه‌های calibration200، large-customer-store، large-vendor، historical-fresh/fresh200. Harness تاریخی و اسکریپت تکرار آن در همین artifact حفظ شده‌اند.
  - اجرای مقدماتی نامعتبر Vendor: `%TEMP%/OrderPro-ImportBench-200-39f00c49b6a9442f95b34d4923ac33b8` (برای traceability، نه مقایسه).
- همه محیط‌های SQL که مرحله capture کامل داشتند صفر DB کاربری باقی‌مانده و صفر dropped event/buffer گزارش کردند. کانتینرهای benchmark با شناسه خودشان حذف شدند. checkout تاریخی موقت D:/OPB-c22bbd6d حذف شد؛ مشکل long-path در checkout اولیه برطرف شد و checkout ناقص باقی نماند. DB واقعی پروژه، Docker containerهای غیرمرتبط، سرویس Production، Git remote و شاخه اصلی دست‌نخورده‌اند.

## ۷. جدول کامل اندازه‌گیری‌ها

مقادیر زیر median مستقل هر ستون (نه الزاماً یک نمونه واحد) برای گروه‌های معتبر هستند. داده برای هر اجرای خام و شمارنده‌های جزئی در CSV/JSON محفوظ است. جدول concurrency یک نمونه per group و failureها جداگانه ارائه می‌شوند.

## Core scenario results — median of verified samples

Allocation MiB is total managed allocation, not resident memory. SQL trips is SqlClient ServerRoundtrips; when the client counter was unavailable, XE completed requests is separately reported. NA is not zero. Earlier 200-item instrumentation was unfiltered; 5000/calibration uses filtered diagnostics. Do not compare the two instrumentations as identical baselines.

| Operation | Scenario | Instrumentation | Items | Verified/total | ms | items/s | SQL commands | Client trips | XE requests | Inspect | Reserve | Tx | Logical reads | SQL CPU ms | Lock wait ms | Alloc MiB | Pricing |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| customer | conflict | unfiltered-client | 1 | 3/3 | 7.3 | 137.02 | 4 | 6 | 4 | 0 | 1 | 1 | 10 | 0 | 0 | 0.28 | 0 |
| customer | conflict | unfiltered-client | 100 | 3/3 | 363.38 | 275.19 | 103 | 105 | 104 | 0 | 100 | 1 | 412 | 0 | 0 | 23.99 | 0 |
| customer | conflict | unfiltered | 200 | 3/3 | 295.1 | 677.73 | 203 | NA | 205 | 0 | 200 | 1 | 858 | 0 | 0 | 86.93 | 0 |
| customer | conflict | unfiltered-client | 201 | 3/3 | 212.54 | 945.71 | 207 | 211 | 209 | 0 | 201 | 2 | 836 | 0 | 0 | 86.85 | 0 |
| customer | conflict | unfiltered-client | 1000 | 3/3 | 1082.35 | 923.92 | 1015 | 1025 | 1020 | 0 | 1000 | 5 | 5193 | 20 | 0 | 433.05 | 0 |
| customer | conflict | filtered | 5000 | 3/3 | 6268.29 | 797.67 | 5075 | 5125 | 5101 | 0 | 5000 | 25 | 47141 | 95 | 0 | 2164.3 | 0 |
| customer | duplicate | unfiltered-client | 1 | 3/3 | 10.68 | 93.6 | 6 | 8 | 7 | 0 | 1 | 1 | 22 | 0 | 0 | 0.33 | 0 |
| customer | duplicate | unfiltered-client | 100 | 3/3 | 173.73 | 575.6 | 108 | 110 | 109 | 0 | 99 | 1 | 1464 | 23 | 0 | 7.01 | 0 |
| customer | duplicate | unfiltered | 200 | 3/3 | 289.49 | 690.86 | 213 | NA | 214 | 0 | 199 | 1 | 2877 | 41 | 0 | 13.39 | 0 |
| customer | duplicate | unfiltered-client | 201 | 3/3 | 239.69 | 838.58 | 217 | 221 | 219 | 0 | 200 | 2 | 2872 | 44 | 0 | 13.53 | 0 |
| customer | duplicate | unfiltered-client | 1000 | 3/3 | 1257.99 | 794.92 | 1069 | 1079 | 1074 | 0 | 999 | 5 | 16069 | 260 | 0 | 66.41 | 0 |
| customer | duplicate | filtered | 5000 | 3/3 | 6711.45 | 745 | 5349 | 5399 | 5374 | 0 | 4999 | 25 | 105749 | 1121 | 0 | 331.5 | 0 |
| customer | fresh | unfiltered-client | 1 | 3/3 | 13.46 | 74.3 | 6 | 8 | 7 | 0 | 1 | 1 | 22 | 0 | 0 | 0.33 | 0 |
| customer | fresh | unfiltered-client | 100 | 3/3 | 187.84 | 532.35 | 109 | 111 | 110 | 0 | 100 | 1 | 1456 | 20 | 0 | 7.15 | 0 |
| customer | fresh | unfiltered | 200 | 3/3 | 262.36 | 762.31 | 214 | NA | 216 | 0 | 200 | 1 | 2888 | 41 | 0 | 13.44 | 0 |
| customer | fresh | filtered | 200 | 20/20 | 248.82 | 803.81 | 214 | 216 | 215 | 0 | 200 | 1 | 2868 | 39 | 0 | 13.31 | 0 |
| customer | fresh | unfiltered-client | 201 | 3/3 | 272.42 | 737.83 | 220 | 224 | 222 | 0 | 201 | 2 | 2928 | 40 | 0 | 13.63 | 0 |
| customer | fresh | unfiltered-client | 1000 | 3/3 | 1294.03 | 772.78 | 1070 | 1080 | 1076 | 0 | 1000 | 5 | 16056 | 241 | 0 | 66.53 | 0 |
| customer | fresh | filtered | 5000 | 3/3 | 7202.31 | 694.22 | 5350 | 5400 | 5376 | 0 | 5000 | 25 | 105259 | 1147 | 0 | 331.23 | 0 |
| customer | mixed | unfiltered-client | 1 | 3/3 | 11.1 | 90.08 | 6 | 8 | 7 | 0 | 1 | 1 | 22 | 0 | 0 | 0.33 | 0 |
| customer | mixed | unfiltered-client | 100 | 3/3 | 190.74 | 524.28 | 107 | 109 | 108 | 0 | 100 | 1 | 930 | 7 | 0 | 10.47 | 0 |
| customer | mixed | unfiltered | 200 | 3/3 | 284.86 | 702.09 | 209 | NA | 210 | 0 | 200 | 1 | 2017 | 37 | 0 | 30.21 | 0 |
| customer | mixed | unfiltered-client | 201 | 3/3 | 248.11 | 810.12 | 215 | 219 | 217 | 0 | 201 | 2 | 2008 | 42 | 0 | 30.4 | 0 |
| customer | mixed | unfiltered-client | 1000 | 3/3 | 1130.3 | 884.72 | 1043 | 1053 | 1048 | 0 | 1000 | 5 | 10614 | 121 | 0 | 230.04 | 0 |
| customer | mixed | filtered | 5000 | 3/3 | 6504.45 | 768.7 | 5213 | 5263 | 5238 | 0 | 5000 | 25 | 75957 | 586 | 0 | 1230.49 | 0 |
| customer | partial | unfiltered-client | 1 | 3/3 | 11.08 | 90.27 | 6 | 8 | 7 | 0 | 1 | 1 | 22 | 0 | 0 | 0.33 | 0 |
| customer | partial | unfiltered-client | 100 | 3/3 | 168.66 | 592.92 | 119 | 121 | 120 | 0 | 100 | 1 | 1421 | 16 | 0 | 6.75 | 0 |
| customer | partial | unfiltered | 200 | 3/3 | 304.03 | 657.82 | 233 | NA | 234 | 0 | 200 | 1 | 2887 | 42 | 0 | 12.69 | 0 |
| customer | partial | unfiltered-client | 201 | 3/3 | 280.92 | 715.51 | 239 | 243 | 241 | 0 | 201 | 2 | 2923 | 44 | 0 | 12.87 | 0 |
| customer | partial | unfiltered-client | 1000 | 3/3 | 1330.24 | 751.74 | 1165 | 1175 | 1170 | 0 | 1000 | 5 | 15793 | 227 | 0 | 62.83 | 0 |
| customer | partial | filtered | 5000 | 3/3 | 7064.81 | 707.73 | 5825 | 5875 | 5851 | 0 | 5000 | 25 | 105730 | 1033 | 0 | 313.63 | 0 |
| customer | replay | unfiltered-client | 1 | 3/3 | 8.56 | 116.88 | 4 | 6 | 5 | 0 | 1 | 1 | 10 | 0 | 0 | 0.28 | 0 |
| customer | replay | unfiltered-client | 100 | 3/3 | 393.29 | 254.26 | 103 | 105 | 104 | 0 | 100 | 1 | 542 | 14 | 0 | 24.02 | 0 |
| customer | replay | filtered | 200 | 20/20 | 279.73 | 716.73 | 203 | 205 | 204 | 0 | 200 | 1 | 953 | 32 | 0 | 86.78 | 0 |
| customer | replay | unfiltered | 200 | 3/3 | 265.6 | 753.02 | 203 | NA | 204 | 0 | 200 | 1 | 998 | 25 | 0 | 86.78 | 0 |
| customer | replay | unfiltered-client | 201 | 3/3 | 255.7 | 786.09 | 207 | 211 | 209 | 0 | 201 | 2 | 975 | 28 | 0 | 86.93 | 0 |
| customer | replay | unfiltered-client | 1000 | 3/3 | 1087.02 | 919.95 | 1015 | 1025 | 1021 | 0 | 1000 | 5 | 5193 | 15 | 0 | 433.29 | 0 |
| customer | replay | filtered | 5000 | 3/3 | 6060.06 | 825.07 | 5075 | 5125 | 5100 | 0 | 5000 | 25 | 47137 | 79 | 0 | 2168.7 | 0 |
| store | conflict | unfiltered-client | 1 | 3/3 | 9.26 | 107.95 | 5 | 7 | 6 | 0 | 1 | 1 | 12 | 0 | 0 | 0.29 | 0 |
| store | conflict | unfiltered-client | 100 | 3/3 | 97.85 | 1022.01 | 104 | 106 | 105 | 0 | 100 | 1 | 414 | 0 | 0 | 20.85 | 0 |
| store | conflict | unfiltered | 200 | 3/3 | 228.9 | 873.75 | 204 | NA | 206 | 0 | 200 | 1 | 857 | 1 | 0 | 76.32 | 0 |
| store | conflict | unfiltered-client | 201 | 3/3 | 251.54 | 799.07 | 209 | 213 | 210 | 0 | 201 | 2 | 888 | 21 | 0 | 76.49 | 0 |
| store | conflict | unfiltered-client | 1000 | 3/3 | 1075.94 | 929.42 | 1020 | 1030 | 1025 | 0 | 1000 | 5 | 4910 | 15 | 0 | 381.13 | 0 |
| store | conflict | filtered | 5000 | 3/3 | 6211.28 | 804.99 | 5100 | 5150 | 5126 | 0 | 5000 | 25 | 47089 | 104 | 0 | 1904.69 | 0 |
| store | duplicate | unfiltered-client | 1 | 3/3 | 14.33 | 69.79 | 7 | 9 | 8 | 0 | 1 | 1 | 29 | 0 | 0 | 0.34 | 0 |
| store | duplicate | unfiltered-client | 100 | 3/3 | 142.43 | 702.09 | 109 | 111 | 109 | 0 | 99 | 1 | 1887 | 30 | 0 | 6.52 | 0 |
| store | duplicate | unfiltered | 200 | 3/3 | 223.81 | 893.63 | 214 | NA | 214 | 0 | 199 | 1 | 3679 | 31 | 0 | 12.91 | 0 |
| store | duplicate | unfiltered-client | 201 | 3/3 | 297.87 | 674.79 | 219 | 223 | 220 | 0 | 200 | 2 | 3824 | 51 | 0 | 13.08 | 0 |
| store | duplicate | unfiltered-client | 1000 | 3/3 | 1372.47 | 728.61 | 1074 | 1084 | 1079 | 0 | 999 | 5 | 19798 | 233 | 0 | 64.12 | 0 |
| store | duplicate | filtered | 5000 | 3/3 | 7147.6 | 699.54 | 5374 | 5424 | 5399 | 0 | 4999 | 25 | 127274 | 1053 | 0 | 322.71 | 0 |
| store | fresh | unfiltered-client | 1 | 3/3 | 12.83 | 77.94 | 7 | 9 | 8 | 0 | 1 | 1 | 29 | 0 | 0 | 0.34 | 0 |
| store | fresh | unfiltered-client | 100 | 3/3 | 120.34 | 830.95 | 110 | 112 | 110 | 0 | 100 | 1 | 1888 | 14 | 0 | 6.61 | 0 |
| store | fresh | filtered | 200 | 20/20 | 235 | 851.11 | 215 | 217 | 216 | 0 | 200 | 1 | 3672 | 34.5 | 0 | 12.82 | 0 |
| store | fresh | unfiltered | 200 | 3/3 | 242.17 | 825.88 | 215 | NA | 217 | 0 | 200 | 1 | 3729 | 47 | 0 | 12.96 | 0 |
| store | fresh | unfiltered-client | 201 | 3/3 | 252.22 | 796.94 | 222 | 226 | 223 | 0 | 201 | 2 | 3881 | 33 | 0 | 13.18 | 0 |
| store | fresh | unfiltered-client | 1000 | 3/3 | 1168.35 | 855.91 | 1075 | 1085 | 1079 | 0 | 1000 | 5 | 19826 | 213 | 0 | 64.12 | 0 |
| store | fresh | filtered | 5000 | 3/3 | 7189.1 | 695.5 | 5375 | 5425 | 5401 | 0 | 5000 | 25 | 125353 | 1094 | 0 | 322.49 | 0 |
| store | mixed | unfiltered-client | 1 | 3/3 | 14.85 | 67.33 | 7 | 9 | 8 | 0 | 1 | 1 | 29 | 0 | 0 | 0.34 | 0 |
| store | mixed | unfiltered-client | 100 | 3/3 | 127.03 | 787.22 | 108 | 110 | 108 | 0 | 100 | 1 | 1156 | 7 | 0 | 9.33 | 0 |
| store | mixed | unfiltered | 200 | 3/3 | 290.84 | 687.67 | 210 | NA | 210 | 0 | 200 | 1 | 2476 | 48 | 0 | 27.23 | 0 |
| store | mixed | unfiltered-client | 201 | 3/3 | 233.53 | 860.72 | 217 | 221 | 218 | 0 | 201 | 2 | 2331 | 23 | 0 | 27.47 | 0 |
| store | mixed | unfiltered-client | 1000 | 3/3 | 1146.91 | 871.91 | 1048 | 1058 | 1054 | 0 | 1000 | 5 | 12321 | 108 | 0 | 205.47 | 0 |
| store | mixed | filtered | 5000 | 3/3 | 6425.79 | 778.11 | 5238 | 5288 | 5264 | 0 | 5000 | 25 | 87048 | 529 | 0 | 1100.16 | 0 |
| store | partial | unfiltered-client | 1 | 3/3 | 12.78 | 78.27 | 7 | 9 | 8 | 0 | 1 | 1 | 29 | 0 | 0 | 0.34 | 0 |
| store | partial | unfiltered-client | 100 | 3/3 | 141.57 | 706.36 | 120 | 122 | 120 | 0 | 100 | 1 | 1818 | 15 | 0 | 6.25 | 0 |
| store | partial | unfiltered | 200 | 3/3 | 252.31 | 792.67 | 234 | NA | 235 | 0 | 200 | 1 | 3591 | 37 | 0 | 12.22 | 0 |
| store | partial | unfiltered-client | 201 | 3/3 | 273.04 | 736.15 | 241 | 245 | 242 | 0 | 201 | 2 | 3612 | 39 | 0 | 12.44 | 0 |
| store | partial | unfiltered-client | 1000 | 3/3 | 1311.74 | 762.35 | 1170 | 1180 | 1174 | 0 | 1000 | 5 | 19225 | 216 | 0 | 60.6 | 0 |
| store | partial | filtered | 5000 | 3/3 | 7292.58 | 685.63 | 5850 | 5900 | 5876 | 0 | 5000 | 25 | 123215 | 966 | 0 | 304.99 | 0 |
| store | replay | unfiltered-client | 1 | 3/3 | 8.05 | 124.16 | 5 | 7 | 6 | 0 | 1 | 1 | 12 | 0 | 0 | 0.29 | 0 |
| store | replay | unfiltered-client | 100 | 3/3 | 125.6 | 796.16 | 104 | 106 | 105 | 0 | 100 | 1 | 578 | 11 | 0 | 20.88 | 0 |
| store | replay | filtered | 200 | 20/20 | 264.57 | 755.96 | 204 | 206 | 205 | 0 | 200 | 1 | 986 | 32 | 0 | 76.38 | 0 |
| store | replay | unfiltered | 200 | 3/3 | 315.39 | 634.13 | 204 | NA | 205 | 0 | 200 | 1 | 1098 | 33 | 0 | 76.39 | 0 |
| store | replay | unfiltered-client | 201 | 3/3 | 243.23 | 826.39 | 209 | 213 | 211 | 0 | 201 | 2 | 938 | 27 | 0 | 76.58 | 0 |
| store | replay | unfiltered-client | 1000 | 3/3 | 999.28 | 1000.72 | 1020 | 1030 | 1024 | 0 | 1000 | 5 | 4910 | 18 | 0 | 381.65 | 0 |
| store | replay | filtered | 5000 | 3/3 | 6055.31 | 825.72 | 5100 | 5150 | 5125 | 0 | 5000 | 25 | 47085 | 116 | 0 | 1912.51 | 0 |
| vendor | archive | unfiltered-client | 1 | 3/3 | 12.27 | 81.52 | 7 | 9 | 7 | 0 | 1 | 1 | 28 | 0 | 0 | 0.28 | 0 |
| vendor | archive | unfiltered-client | 100 | 3/3 | 136.49 | 732.65 | 110 | 112 | 112 | 0 | 100 | 1 | 1831 | 9 | 0 | 4.37 | 0 |
| vendor | archive | unfiltered | 200 | 3/3 | 301.25 | 663.91 | 215 | NA | 216 | 0 | 200 | 1 | 3411 | 16 | 0 | 8.56 | 0 |
| vendor | archive | unfiltered-client | 201 | 3/3 | 258.66 | 777.08 | 216 | 218 | 216 | 0 | 201 | 1 | 3491 | 24 | 0 | 8.7 | 0 |
| vendor | archive | unfiltered-client | 1000 | 3/3 | 1030.2 | 970.69 | 1053 | 1055 | 1054 | 0 | 1000 | 1 | 18929 | 142 | 0 | 41.77 | 0 |
| vendor | archive | filtered | 5000 | 3/3 | 4349.29 | 1149.61 | 5244 | 5246 | 5245 | 0 | 5000 | 1 | 120110 | 65 | 0 | 192.3 | 0 |
| vendor | archiveMixed | unfiltered-client | 1 | 3/3 | 13.15 | 76.06 | 8 | 10 | 8 | 1 | 1 | 1 | 29 | 0 | 0 | 0.31 | 1 |
| vendor | archiveMixed | unfiltered-client | 100 | 3/3 | 128.39 | 778.88 | 160 | 162 | 212 | 50 | 100 | 1 | 1892 | 1 | 0 | 5.92 | 1 |
| vendor | archiveMixed | unfiltered | 200 | 3/3 | 399.52 | 500.6 | 315 | NA | 414 | 100 | 200 | 1 | 3706 | 2 | 0 | 11.62 | 1 |
| vendor | archiveMixed | unfiltered-client | 201 | 3/3 | 240.79 | 834.74 | 317 | 319 | 418 | 101 | 201 | 1 | 3842 | 2 | 0 | 11.8 | 1 |
| vendor | archiveMixed | unfiltered-client | 1000 | 3/3 | 1561.61 | 640.36 | 1553 | 1555 | 2054 | 500 | 1000 | 1 | 21307 | 150 | 0 | 57.18 | 1 |
| vendor | archiveMixed | filtered | 5000 | 3/3 | 10228.02 | 488.85 | 7744 | 7746 | 10245 | 2500 | 5000 | 1 | 571875 | 4119 | 0 | 255.85 | 1 |
| vendor | conflict | unfiltered-client | 1 | 3/3 | 9.06 | 110.36 | 6 | 8 | 8 | 1 | 1 | 1 | 16 | 0 | 0 | 0.28 | 0 |
| vendor | conflict | unfiltered-client | 100 | 3/3 | 151.64 | 659.47 | 204 | 206 | 306 | 100 | 100 | 1 | 818 | 0 | 0 | 10.61 | 0 |
| vendor | conflict | unfiltered | 200 | 3/3 | 375.86 | 532.11 | 404 | NA | 605 | 200 | 200 | 1 | 1636 | 1 | 0 | 31 | 0 |
| vendor | conflict | unfiltered-client | 201 | 3/3 | 285.69 | 703.57 | 406 | 408 | 605 | 201 | 201 | 1 | 1625 | 0 | 0 | 31.35 | 0 |
| vendor | conflict | unfiltered-client | 1000 | 3/3 | 1985.79 | 503.58 | 2004 | 2006 | 3002 | 1000 | 1000 | 1 | 10530 | 134 | 0 | 550.79 | 0 |
| vendor | conflict | filtered | 5000 | 3/3 | 14075.67 | 355.22 | 10004 | 10006 | 15005 | 5000 | 5000 | 1 | 70623 | 48 | 0 | 12632.98 | 0 |
| vendor | distinct | unfiltered-client | 1 | 3/3 | 12.82 | 78.02 | 8 | 10 | 10 | 1 | 1 | 1 | 31 | 0 | 0 | 0.31 | 1 |
| vendor | distinct | unfiltered-client | 100 | 3/3 | 236.86 | 422.18 | 309 | 311 | 410 | 100 | 100 | 1 | 2469 | 4 | 0 | 8.87 | 1 |
| vendor | distinct | unfiltered | 200 | 3/3 | 672.16 | 297.55 | 614 | NA | 814 | 200 | 200 | 1 | 6096 | 12 | 0 | 17.48 | 1 |
| vendor | distinct | unfiltered-client | 201 | 3/3 | 557.94 | 360.25 | 617 | 619 | 817 | 201 | 201 | 1 | 5126 | 17 | 0 | 17.85 | 1 |
| vendor | distinct | unfiltered-client | 1000 | 3/3 | 2992.17 | 334.21 | 3052 | 3054 | 4052 | 1000 | 1000 | 1 | 89662 | 303 | 0 | 87.04 | 1 |
| vendor | distinct | filtered | 5000 | 3/3 | 16789.81 | 297.8 | 15243 | 15245 | 20245 | 5000 | 5000 | 1 | 595964 | 695 | 0 | 376.01 | 1 |
| vendor | duplicate | unfiltered-client | 1 | 3/3 | 13.88 | 72.07 | 8 | 10 | 11 | 1 | 1 | 1 | 35 | 1 | 0 | 0.31 | 1 |
| vendor | duplicate | unfiltered-client | 100 | 3/3 | 175.25 | 570.61 | 209 | 211 | 310 | 100 | 99 | 1 | 2071 | 6 | 0 | 7.05 | 1 |
| vendor | duplicate | unfiltered | 200 | 3/3 | 402.13 | 497.35 | 414 | NA | 612 | 200 | 199 | 1 | 4090 | 4 | 0 | 13.92 | 1 |
| vendor | duplicate | unfiltered-client | 201 | 3/3 | 338.01 | 594.65 | 415 | 417 | 615 | 201 | 199 | 1 | 4033 | 1 | 0 | 13.95 | 1 |
| vendor | duplicate | unfiltered-client | 1000 | 3/3 | 1807 | 553.4 | 2051 | 2053 | 3051 | 1000 | 998 | 1 | 23512 | 153 | 0 | 68.73 | 1 |
| vendor | duplicate | filtered | 5000 | 3/3 | 7766.88 | 643.76 | 10241 | 10243 | 15243 | 5000 | 4998 | 1 | 143372 | 41 | 0 | 301.08 | 1 |
| vendor | fresh | unfiltered-client | 1 | 3/3 | 12.49 | 80.07 | 8 | 10 | 10 | 1 | 1 | 1 | 31 | 0 | 0 | 0.32 | 1 |
| vendor | fresh | unfiltered-client | 100 | 3/3 | 163.99 | 609.8 | 210 | 212 | 312 | 100 | 100 | 1 | 2058 | 1 | 0 | 7.08 | 1 |
| vendor | fresh | filtered | 200 | 20/20 | 368.73 | 542.5 | 415 | 417 | 614 | 200 | 200 | 1 | 4073.5 | 2 | 0 | 12.78 | 1 |
| vendor | fresh | unfiltered | 200 | 3/3 | 429.24 | 465.94 | 415 | NA | 616 | 200 | 200 | 1 | 4116 | 7 | 0 | 13.95 | 1 |
| vendor | fresh | unfiltered-client | 201 | 3/3 | 396.18 | 507.34 | 417 | 419 | 617 | 201 | 201 | 1 | 4129 | 15 | 0 | 14.13 | 1 |
| vendor | fresh | unfiltered-client | 1000 | 3/3 | 1883.69 | 530.87 | 2053 | 2055 | 3053 | 1000 | 1000 | 1 | 23523 | 157 | 0 | 68.88 | 1 |
| vendor | fresh | filtered | 5000 | 3/3 | 7936.75 | 629.98 | 10244 | 10246 | 15245 | 5000 | 5000 | 1 | 145890 | 35 | 0 | 301.14 | 1 |
| vendor | mixed | unfiltered-client | 1 | 3/3 | 12.99 | 76.97 | 8 | 10 | 9 | 1 | 1 | 1 | 33 | 0 | 0 | 0.31 | 1 |
| vendor | mixed | unfiltered-client | 100 | 3/3 | 164.17 | 609.14 | 208 | 210 | 309 | 100 | 100 | 1 | 1432 | 0 | 0 | 7.62 | 1 |
| vendor | mixed | unfiltered | 200 | 3/3 | 399.88 | 500.15 | 410 | NA | 610 | 200 | 200 | 1 | 2971 | 10 | 0 | 17.52 | 1 |
| vendor | mixed | unfiltered-client | 201 | 3/3 | 398.54 | 504.34 | 412 | 414 | 613 | 201 | 201 | 1 | 3036 | 24 | 0 | 17.7 | 1 |
| vendor | mixed | unfiltered-client | 1000 | 3/3 | 1827.38 | 547.23 | 2029 | 2031 | 3029 | 1000 | 1000 | 1 | 17204 | 133 | 0 | 185.75 | 1 |
| vendor | mixed | filtered | 5000 | 3/3 | 10967.09 | 455.91 | 10125 | 10127 | 15127 | 5000 | 5000 | 1 | 328499 | 1942 | 0 | 3367.54 | 1 |
| vendor | partial | unfiltered-client | 1 | 3/3 | 12.32 | 81.14 | 8 | 10 | 8 | 1 | 1 | 1 | 30 | 0 | 0 | 0.31 | 1 |
| vendor | partial | unfiltered-client | 100 | 3/3 | 168.89 | 592.1 | 220 | 222 | 321 | 100 | 100 | 1 | 1978 | 1 | 0 | 6.99 | 1 |
| vendor | partial | unfiltered | 200 | 3/3 | 403.2 | 496.04 | 434 | NA | 633 | 200 | 200 | 1 | 4004 | 7 | 0 | 13.66 | 1 |
| vendor | partial | unfiltered-client | 201 | 3/3 | 351.74 | 571.44 | 436 | 438 | 636 | 201 | 201 | 1 | 3999 | 17 | 0 | 13.83 | 1 |
| vendor | partial | unfiltered-client | 1000 | 3/3 | 1770.11 | 564.94 | 2148 | 2150 | 3148 | 1000 | 1000 | 1 | 22943 | 29 | 0 | 67.23 | 1 |
| vendor | partial | filtered | 5000 | 3/3 | 8661.94 | 577.24 | 10720 | 10722 | 15721 | 5000 | 5000 | 1 | 138809 | 28 | 0 | 297.54 | 1 |
| vendor | replay | unfiltered-client | 1 | 3/3 | 11.5 | 86.96 | 6 | 8 | 7 | 1 | 1 | 1 | 20 | 1 | 0 | 0.28 | 0 |
| vendor | replay | unfiltered-client | 100 | 3/3 | 240.6 | 415.63 | 204 | 206 | 305 | 100 | 100 | 1 | 978 | 10 | 0 | 10.63 | 0 |
| vendor | replay | filtered | 200 | 20/20 | 364.24 | 549.16 | 404 | 406 | 604.5 | 200 | 200 | 1 | 1787 | 20 | 0 | 29.96 | 0 |
| vendor | replay | unfiltered | 200 | 3/3 | 446.3 | 448.12 | 404 | NA | 605 | 200 | 200 | 1 | 1730 | 13 | 0 | 31.02 | 0 |
| vendor | replay | unfiltered-client | 201 | 3/3 | 330.44 | 608.28 | 406 | 408 | 608 | 201 | 201 | 1 | 1832 | 24 | 0 | 31.38 | 0 |
| vendor | replay | unfiltered-client | 1000 | 3/3 | 1964.62 | 509 | 2004 | 2006 | 3003 | 1000 | 1000 | 1 | 10530 | 132 | 0 | 550.92 | 0 |
| vendor | replay | filtered | 5000 | 3/3 | 13999.13 | 357.16 | 10004 | 10006 | 15006 | 5000 | 5000 | 1 | 70623 | 41 | 0 | 12633.67 | 0 |

## Bounded concurrent requests (one run per group)

| Operation | Scenario | Items/request | Concurrent | Verified | Wall ms | Completed successes | Rejected | Failed requests | Deadlocks | Lock wait ms | Receipts |
|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|
| customer | conflicting | 200 | 1 | True | 335.7447 | 200 | 0 |  | 0 | 0 | 200 |
| customer | conflicting | 200 | 2 | True | 2339.7214 | 200 | 200 |  | 1 | 3981 | 200 |
| customer | conflicting | 200 | 4 | True | 3312.4491 | 200 | 600 |  | 3 | 10233 | 200 |
| customer | identical | 200 | 1 | True | 340.0914 | 200 | 0 |  | 0 | 0 | 200 |
| customer | identical | 200 | 2 | True | 5026.3712 | 400 | 0 |  | 1 | 9027 | 200 |
| customer | identical | 200 | 4 | True | 1228.8966 | 800 | 0 |  | 3 | 2263 | 200 |
| customer | independent | 200 | 1 | True | 365.9549 | 200 | 0 |  | 0 | 0 | 200 |
| customer | independent | 200 | 2 | True | 2217.8978 | 400 | 0 |  | 1 | 3272 | 400 |
| customer | independent | 200 | 4 | False |  |  |  |  |  |  |  |
| customer | overlap | 200 | 1 | True | 274.229 | 200 | 0 |  | 0 | 0 | 200 |
| customer | overlap | 200 | 2 | True | 1257.2043 | 400 | 0 |  | 1 | 1660 | 400 |
| customer | overlap | 200 | 4 | False |  |  |  |  |  |  |  |
| customer | conflicting | 1000 | 1 | True | 1220.9343 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| customer | conflicting | 1000 | 2 | True | 11627.8786 | 1000 | 1000 | 0 | 4 | 20007 | 1000 |
| customer | conflicting | 1000 | 4 | True | 8053.4343 | 1000 | 3000 | 0 | 12 | 26347 | 1000 |
| customer | identical | 1000 | 1 | True | 1335.9854 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| customer | identical | 1000 | 2 | False | 5157.7578 | 1000 | 0 | 1 | 2 | 2862 | 1000 |
| customer | identical | 1000 | 4 | True | 9709.5623 | 4000 | 0 | 0 | 12 | 32780 | 1000 |
| customer | independent | 1000 | 1 | True | 1257.0212 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| customer | independent | 1000 | 2 | False | 8991.6469 | 1000 | 0 | 1 | 2 | 12821 | 1000 |
| customer | independent | 1000 | 4 | False | 3775.4358 | 1000 | 0 | 3 | 7 | 7932 | 1200 |
| customer | overlap | 1000 | 1 | True | 1281.3682 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| customer | overlap | 1000 | 2 | False | 2483.8962 | 1000 | 0 | 1 | 2 | 2587 | 1000 |
| customer | overlap | 1000 | 4 | False | 4151.8763 | 1000 | 0 | 3 | 6 | 10361 | 1000 |
| store | conflicting | 200 | 1 | True | 222.3087 | 200 | 0 |  | 0 | 0 | 200 |
| store | conflicting | 200 | 2 | True | 1135.0021 | 200 | 200 |  | 1 | 1471 | 200 |
| store | conflicting | 200 | 4 | True | 1569.7686 | 200 | 600 |  | 3 | 3759 | 200 |
| store | identical | 200 | 1 | True | 238.9878 | 200 | 0 |  | 0 | 0 | 200 |
| store | identical | 200 | 2 | True | 2833.3312 | 400 | 0 |  | 1 | 4678 | 200 |
| store | identical | 200 | 4 | True | 1782.0784 | 800 | 0 |  | 3 | 4479 | 200 |
| store | independent | 200 | 1 | True | 259.5882 | 200 | 0 |  | 0 | 0 | 200 |
| store | independent | 200 | 2 | False |  |  |  |  |  |  |  |
| store | independent | 200 | 4 | False |  |  |  |  |  |  |  |
| store | overlap | 200 | 1 | True | 246.6006 | 200 | 0 |  | 0 | 0 | 200 |
| store | overlap | 200 | 2 | True | 678.2773 | 400 | 0 |  | 1 | 416 | 400 |
| store | overlap | 200 | 4 | False |  |  |  |  |  |  |  |
| store | conflicting | 1000 | 1 | True | 1360.8328 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| store | conflicting | 1000 | 2 | True | 3323.0216 | 1000 | 1000 | 0 | 4 | 3955 | 1000 |
| store | conflicting | 1000 | 4 | True | 11160.7416 | 1000 | 3000 | 0 | 12 | 38490 | 1000 |
| store | identical | 1000 | 1 | True | 1264.6369 | 1000 | 0 | 0 | 0 | 1 | 1000 |
| store | identical | 1000 | 2 | False | 3744.6667 | 1000 | 0 | 1 | 2 | 5239 | 1000 |
| store | identical | 1000 | 4 | False | 8971.7987 | 1000 | 0 | 3 | 6 | 26505 | 1000 |
| store | independent | 1000 | 1 | True | 1195.8926 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| store | independent | 1000 | 2 | False | 8595.3818 | 1000 | 0 | 1 | 2 | 14507 | 1000 |
| store | independent | 1000 | 4 | False | 4904.2917 | 1000 | 0 | 3 | 6 | 10737 | 1000 |
| store | overlap | 1000 | 1 | True | 1204.698 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| store | overlap | 1000 | 2 | False | 1992.5653 | 1000 | 0 | 1 | 2 | 1711 | 1000 |
| store | overlap | 1000 | 4 | False | 4293.2904 | 1000 | 0 | 3 | 8 | 11028 | 1200 |
| vendor | conflicting | 200 | 1 | True | 390.209 | 200 | 0 |  | 0 | 0 | 200 |
| vendor | conflicting | 200 | 2 | True | 2471.8816 | 200 | 200 |  | 1 | 4103 | 200 |
| vendor | conflicting | 200 | 4 | True | 4160.6088 | 200 | 600 |  | 3 | 13857 | 200 |
| vendor | identical | 200 | 1 | True | 424.1548 | 200 | 0 |  | 0 | 0 | 200 |
| vendor | identical | 200 | 2 | True | 4917.3029 | 400 | 0 |  | 1 | 8738 | 200 |
| vendor | identical | 200 | 4 | True | 2225.4416 | 800 | 0 |  | 3 | 5901 | 200 |
| vendor | independent | 200 | 1 | True | 394.7538 | 200 | 0 |  | 0 | 0 | 200 |
| vendor | independent | 200 | 2 | True | 3182.4956 | 400 | 0 |  | 1 | 5085 | 400 |
| vendor | independent | 200 | 4 | False |  |  |  |  |  |  |  |
| vendor | overlap | 200 | 1 | True | 468.5593 | 200 | 0 |  | 0 | 0 | 200 |
| vendor | overlap | 200 | 2 | True | 1296.2123 | 400 | 0 |  | 1 | 1466 | 400 |
| vendor | overlap | 200 | 4 | True | 1769.9584 | 800 | 0 |  | 3 | 4415 | 800 |
| vendor | conflicting | 1000 | 1 | True | 1549.525 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| vendor | conflicting | 1000 | 2 | True | 3214.112 | 1000 | 1000 | 0 | 0 | 1364 | 1000 |
| vendor | conflicting | 1000 | 4 | True | 5952.5751 | 1000 | 3000 | 0 | 0 | 8451 | 1000 |
| vendor | identical | 1000 | 1 | True | 1662.4856 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| vendor | identical | 1000 | 2 | True | 4881.2153 | 2000 | 0 | 0 | 1 | 4789 | 1000 |
| vendor | identical | 1000 | 4 | True | 5743.982 | 4000 | 0 | 0 | 3 | 9409 | 1000 |
| vendor | independent | 1000 | 1 | True | 1785.771 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| vendor | independent | 1000 | 2 | True | 3882.215 | 2000 | 0 | 0 | 1 | 1858 | 2000 |
| vendor | independent | 1000 | 4 | False | 7884.2773 | 2000 | 0 | 2 | 5 | 17644 | 2000 |
| vendor | overlap | 1000 | 1 | True | 1774.6105 | 1000 | 0 | 0 | 0 | 0 | 1000 |
| vendor | overlap | 1000 | 2 | True | 2638.8521 | 2000 | 0 | 0 | 1 | 997 | 2000 |
| vendor | overlap | 1000 | 4 | True | 4395.2188 | 4000 | 0 | 0 | 3 | 6908 | 4000 |

### Failed samples

- customer / concurrency-independent / 200 x 4: Transaction (Process ID 74) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- customer / concurrency-overlap / 200 x 4: Transaction (Process ID 74) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-independent / 200 x 2: Transaction (Process ID 76) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-independent / 200 x 4: Transaction (Process ID 76) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-overlap / 200 x 4: Transaction (Process ID 76) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- vendor / concurrency-independent / 200 x 4: Transaction (Process ID 55) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- customer / concurrency-independent / 1000 x 2: An exception has been raised that is likely due to a transient failure. Consider enabling transient error resiliency by adding 'EnableRetryOnFailure' to the 'UseSqlServer' call.
- customer / concurrency-identical / 1000 x 2: Transaction (Process ID 82) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- customer / concurrency-overlap / 1000 x 2: Transaction (Process ID 79) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- customer / concurrency-independent / 1000 x 4: An exception has been raised that is likely due to a transient failure. Consider enabling transient error resiliency by adding 'EnableRetryOnFailure' to the 'UseSqlServer' call.
- customer / concurrency-overlap / 1000 x 4: Transaction (Process ID 78) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-independent / 1000 x 2: An exception has been raised that is likely due to a transient failure. Consider enabling transient error resiliency by adding 'EnableRetryOnFailure' to the 'UseSqlServer' call.
- store / concurrency-identical / 1000 x 2: Transaction (Process ID 78) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-overlap / 1000 x 2: Transaction (Process ID 78) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-independent / 1000 x 4: Transaction (Process ID 76) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-identical / 1000 x 4: Transaction (Process ID 78) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- store / concurrency-overlap / 1000 x 4: Transaction (Process ID 78) was deadlocked on lock resources with another process and has been chosen as the deadlock victim. Rerun the transaction.
- vendor / concurrency-independent / 1000 x 4: An exception has been raised that is likely due to a transient failure. Consider enabling transient error resiliency by adding 'EnableRetryOnFailure' to the 'UseSqlServer' call.
