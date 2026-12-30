# IDEM-PERF-02 — Shared Business Idempotency Batch Inspection

## محدوده و مبنا

شاخه واقعی `fix/agents`، HEAD برابر `13a3d77e03c0e1ac1554b23916c192cdfa7db0d2`؛ تغییرات محلی قبل از شروع (از جمله قفل تراکنشی IDEM-PERF-01 در سه Import و تغییرات مستقل Store Coverage) حفظ شدند. مبنای مقایسه، Build همان Working Tree پیش از Batch Inspection، با قفل PERF-01 موجود است؛ نه نسخه تاریخی بدون قفل. فقط BuildingBlocks و پایلوت Customers و آزمون‌های مرتبط تغییر کردند. هیچ Migration، Commit، Push، Deploy یا تغییر منطق کسب‌وکار انجام نشد.

## معماری و جریان اجرا

1. Handler فقط لیست آیتم‌های غیر Archive و تعریف‌های typed از CustomersOperations را به `IBusinessIdempotency<CustomersWriteModule>.InspectBatchAsync` می‌دهد.
2. GenericBusinessIdempotency اعتبار کلید و Prepare را مانند InspectAsync اجرا می‌کند. API همان `IdempotencyInspection<TResult>` را به ترتیب ورودی بازمی‌گرداند. کلید نامعتبر Conflict با همان خطای KeyRequired است. OperationName/Scope/Key، Fingerprint نسخه‌دار و سازگاری و Deserialize با مسیر scalar مشترک‌اند.
3. حداکثر ۵۰۰ تعریف eligible در هر فراخوانی Store؛ ورودی خالی صفر SQL؛ اجرای sequential روی scoped DbContext. Store برای بیش از ۵۰۰ یا تعریف خاص خطای قراردادی می‌دهد؛ Executor ورودی بزرگ را تقسیم می‌کند.
4. ModuleIdempotencyStore از یک JSON پارامتری شامل ordinal و سه فیلد هویت استفاده می‌کند. `OPENJSON WITH` انواع nvarchar(100/160/160) مطابق مدل EF دارد؛ JOIN روی سه ستون یکتای IdempotencyRecords از schema مالک که MessagingSql از مدل EF استخراج می‌کند. SQL Server مرجع collation است؛ duplicate/alias با ordinal جداگانه حفظ می‌شود. هیچ تجمیع کلید در CLR یا SQL concatenation برای داده ورودی نیست. فقط تطبیق‌های موجود materialize می‌شوند.
5. همان InspectCurrent و ResolveInspectionAsync نتیجه‌های Available، Replay، Conflict، Incomplete و InvalidEvidence را محاسبه می‌کنند. Receipt فاقد سطر durable همچنان Available و advisory است، حتی اگر در همان batch کلید تکراری باشد.
6. تعریف‌های دارای historical identity، RecordId، callback و BusinessReference (از جمله storage تاریخی دارای reader خارجی) مسیر scalar را صریحاً حفظ می‌کنند. این fallbackها مشمول بودجه set-based نیستند. نسخه قبلی fingerprint روی همان identity، ResourceReference، NoResponse و TypedSnapshot پشتیبانی می‌شوند.
7. Pricing فقط برای تعاریف بدون HasResult، با HashSet شناسه شعب، بیرون تراکنش و application lock. Archive و رفتار validation/authorization ثابت‌اند. Reserve برای هر آیتم داخل همان تراکنش Serializable، قفل PERF-01، retry محدود و UnitOfWork مالک باقی مانده‌اند. Inspection نه write دارد، نه EF tracking، نه transaction جدید؛ از connection، transaction جاری و timeout موجود استفاده می‌کند. BusinessIdempotencyStore خام در Handler تزریق نشده است.

## بودجه SQL و پلان واقعی

| تعداد تعریف distinct معتبر | SQL command واقعی |
|---:|---:|
| 0 | 0 |
| 1 | 1 |
| 200 | 1 |
| 500 | 1 |
| 501 | 2 |
| 1000 | 2 |
| 5000 | 10 |

تست مستقیم روی SQL Server واقعی شمارش SqlClient DiagnosticListener را (شامل Dapper و EF) تأیید کرد. در پلان واقعی روی ۱۰٬۰۰۰ receipt مصنوعی + ۷ رکورد صحت، ۵۰۰ ورودی (۲۵۰ موجود و ۲۵۰ غایب) یک Nested Loops plan داشت: OPENJSON برآورد ۵۰ و Actual ۵۰۰؛ Index Seek روی IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey با ۵۰۰ اجرا، ۲۵۰ match و ۱۴۲۰ خواندن منطقی، سپس Clustered Index Seek روی PK با ۲۵۰ اجرا و ۴۷۶ خواندن. نه scan جدول receipt و نه implicit conversion مانع seek مشاهده شد. برآورد ثابت ۵۰ برای OPENJSON مشاهده شد؛ آماری برای workload تولید یا collation سفارشی خارج از مدل فعلی ارائه نمی‌شود. Compatibility level محیط 160؛ OPENJSON به 130+ نیاز دارد. ستون‌های هویت طبق مدل فعلی Unicode و collation پیش‌فرض دیتابیس هستند.

## مقایسه عملکرد

SQL Server 2022 Developer واقعی در دو کانتینر موقت متوالی، .NET 10، ۱۷ Migration، compatibility 160، RCSI فعال و isolation تراکنش نگارش Serializable. Harness یکسان IDEM-FINAL-01A؛ همان fixture و اندازه‌ها و شش سناریو. یک نمونه گرم‌شده برای هر جفت (نه P95/P99 یا برآورد پایدار Production). Baseline پیش از کد جدید اجرا شد؛ Candidate همان معیارها به‌علاوه شمارش API دسته‌ای و تعداد منطقی آیتم‌ها دارد. زمان‌های دیوار و تخصیص تحت instrumentation process-wide هستند؛ SQL logical reads از XE، SQL client round trips از driver؛ این دو معیار یکسان نیستند. شمارش دقیق SQL Inspection مستقل از نوسان زمان با تست بودجه نیز اثبات شد. همه ۶۰ نمونه صحت کسب‌وکار، receipt نهایی، Pricing و نبود deadlock در اجراهای ترتیبی را پاس کردند. 32,405 SQL inspection → 73 در کل ماتریس (99.77% کاهش)؛ 5000 → 10 (99.8%) برای ۵۰۰۰ upsert؛ 2500 → 5 برای mixed archive.

| تعداد | سناریو | زمان قبل → بعد (ms) | نرخ قبل → بعد (item/s) | SQL Inspection قبل → بعد | کل رفت‌وبرگشت قبل → بعد |
|---:|---|---:|---:|---:|---:|
| 200 | fresh | 559.9 → 371.8 | 357.2 → 537.9 | 200 → 1 | 418 → 219 |
| 200 | replay | 605.6 → 498.7 | 330.2 → 401 | 200 → 1 | 407 → 208 |
| 200 | mixed | 439.3 → 282.8 | 455.3 → 707.3 | 200 → 1 | 413 → 214 |
| 200 | conflict | 552.5 → 449.3 | 362 → 445.2 | 200 → 1 | 407 → 208 |
| 200 | archive | 553.5 → 506.8 | 361.4 → 394.6 | 0 → 0 | 218 → 218 |
| 200 | archiveMixed | 426.7 → 377.7 | 468.8 → 529.5 | 100 → 1 | 318 → 219 |
| 500 | fresh | 974.1 → 599.6 | 513.3 → 833.9 | 500 → 1 | 1032 → 533 |
| 500 | replay | 955.9 → 563.7 | 523.1 → 887.1 | 500 → 1 | 1007 → 508 |
| 500 | mixed | 883.1 → 784.9 | 566.2 → 637 | 500 → 1 | 1020 → 521 |
| 500 | conflict | 915.4 → 529.3 | 546.2 → 944.7 | 500 → 1 | 1007 → 508 |
| 500 | archive | 562 → 543 | 889.8 → 920.8 | 0 → 0 | 532 → 532 |
| 500 | archiveMixed | 823.2 → 614.5 | 607.4 → 813.6 | 250 → 1 | 782 → 533 |
| 501 | fresh | 993.3 → 588.2 | 504.4 → 851.7 | 501 → 2 | 1034 → 535 |
| 501 | replay | 993 → 576.4 | 504.5 → 869.2 | 501 → 2 | 1009 → 510 |
| 501 | mixed | 936.6 → 949.4 | 534.9 → 527.7 | 501 → 2 | 1022 → 523 |
| 501 | conflict | 931.1 → 578 | 538.1 → 866.8 | 501 → 2 | 1009 → 510 |
| 501 | archive | 548.2 → 555.3 | 913.9 → 902.3 | 0 → 0 | 533 → 533 |
| 501 | archiveMixed | 766 → 637.3 | 654 → 786.2 | 251 → 1 | 784 → 534 |
| 1000 | fresh | 2023.3 → 1048 | 494.2 → 954.2 | 1000 → 2 | 2056 → 1058 |
| 1000 | replay | 2014.7 → 1137.4 | 496.3 → 879.2 | 1000 → 2 | 2007 → 1009 |
| 1000 | mixed | 1901.2 → 1021.3 | 526 → 979.1 | 1000 → 2 | 2032 → 1034 |
| 1000 | conflict | 1890.6 → 1165.4 | 528.9 → 858.1 | 1000 → 2 | 2007 → 1009 |
| 1000 | archive | 1119.8 → 1082.9 | 893 → 923.4 | 0 → 0 | 1056 → 1056 |
| 1000 | archiveMixed | 1827.4 → 1177.2 | 547.2 → 849.5 | 500 → 1 | 1556 → 1057 |
| 5000 | fresh | 8410 → 4382.7 | 594.5 → 1140.9 | 5000 → 10 | 10247 → 5257 |
| 5000 | replay | 13613.2 → 9735.6 | 367.3 → 513.6 | 5000 → 10 | 10007 → 5017 |
| 5000 | mixed | 11104.6 → 9393.7 | 450.3 → 532.3 | 5000 → 10 | 10128 → 5138 |
| 5000 | conflict | 13227.4 → 10087.4 | 378 → 495.7 | 5000 → 10 | 10007 → 5017 |
| 5000 | archive | 4403 → 4393.3 | 1135.6 → 1138.1 | 0 → 0 | 5247 → 5247 |
| 5000 | archiveMixed | 10333.9 → 8491.8 | 483.8 → 588.8 | 2500 → 5 | 7747 → 5252 |

### هزینه SQL، تخصیص و تراکنش در ۵۰۰۰ آیتم

| سناریو | خواندن منطقی SQL قبل → بعد | تخصیص تجمعی MiB قبل → بعد | زمان تراکنش ms قبل → بعد | فراخوانی Pricing قبل → بعد |
|---|---:|---:|---:|---:|
| fresh | 112394 → 102455 | 301.9 → 204.6 | 4504.9 → 4351.4 | 1 → 1 |
| replay | 60746 → 63013 | 12635.2 → 12533.9 | 9917.8 → 9653.9 | 0 → 0 |
| mixed | 531290 → 543822 | 3367.8 → 3269.2 | 7507.8 → 9329.2 | 1 → 1 |
| conflict | 60672 → 72550 | 12632.8 → 12533.2 | 9512 → 10019.1 | 0 → 0 |
| archive | 117685 → 121221 | 193 → 193.2 | 4391.3 → 4388.1 | 0 → 0 |
| archiveMixed | 572402 → 567900 | 256.5 → 208.1 | 8566.2 → 8464 | 1 → 1 |

## تحلیل و محدودیت‌ها

- در ۵۰۰۰ آیتم Fresh زمان از ۸٫۴۱ به ۴٫۳۸ ثانیه و نرخ از ۵۹۴٫۵ به ۱۱۴۰٫۹ آیتم بر ثانیه رسیده است (نمونه مشاهده‌شده، نه تضمین نرخ پایدار). Full Replay از ۱۳٫۶۱ به ۹٫۷۴ ثانیه می‌رسد؛ هیچ Pricing call یا mutation تکراری در replay/conflict رخ نداد. Archive-only صفر Inspection در هر دو و عملکرد تقریباً ثابت.
- تعداد Reserve در همه نمونه‌های ۵۰۰۰ برابر ۵۰۰۰ باقی مانده است. SQL logical reads برای برخی replay/mixed/conflict بیشتر شد، ولی تعداد درخواست‌ها کمتر است؛ همه معیارها به یک جهت حرکت نکردند.
- در Replay ۵۰۰۰ هنوز حدود 12.24 GiB تخصیص تجمعی (نه RAM نگه‌داشته‌شده) وجود دارد. DetectChanges تکراری در `ModuleIdempotencyStore.ReserveCoreAsync` طبق IDEM-FINAL-01A گلوگاه بعدی است؛ به این مسیر دست زده نشده. پیشنهاد بعدی IDEM-PERF-03 برای اصلاح هدفمند Replay/EF Local بدون تضعیف authoritative Reserve و alias/staged evidence؛ سپس Batch Reservation با پذیرش مستقل. N+1 VendorBranch نیز همچنان خارج از این تسک است.
- نتایج نهایی تست‌ها و رگرسیون هم‌زمانی PERF-01 در انتهای همین سند ثبت شده است.

## منابع قابل بازبینی

- CSV همه ۶۰ نمونه: [idem-perf-02-batch-inspection-results.csv](idem-perf-02-batch-inspection-results.csv)؛ شامل logical inspection، scalar/batch API، physical SQL، reserve/complete، wall time، XE reads/CPU، allocation، transaction، Pricing، نتیجه، deadlock و raw source.
- Baseline: `%TEMP%/OrderPro-Perf02-baseline-a92feb11a8614ca2938a1bfcc8e4286e`.
- Candidate: `%TEMP%/OrderPro-Perf02-candidate-2f6c3187ae8c48de9c92c9111de401ee`.
- Plan: `%TEMP%/OrderPro-Perf02-finaltests-31683b95cff0427e9df3eb093e30c1c9/actual-plan.xml`. XE در دو اجرای performance صفر dropped event/buffer و صفر DB باقی‌مانده ثبت کرد؛ کانتینرها متوقف و حذف شدند.
- دستور بازتولید پس از Build Release: `Run-ImportBenchmark.ps1 -Sizes '200,500,501,1000,5000' -Repeats 1 -Operations 'vendor' -Scenarios 'fresh,replay,mixed,conflict,archive,archiveMixed'`. هر A/B باید روی نسخه baseline دارای PERF-01 و candidate به‌صورت جداگانه اجرا شود.

## نتیجه نهایی: PASS در محیط ایزوله

- Build کامل Release `dotnet build OrderPro.slnx -c Release --no-restore -v quiet`: ۰ خطا، ۰ هشدار.
- ۱۱۹ Unit Tests: GenericIdempotencyExecutorTests (30)، TypedIdempotencyExecutorTests (66)، IdempotencyPreflightTests (19)، CustomersOperationGoldenTests (4). شامل ۷ boundary case، ترتیب، mixed statuses، cancellation، typed historical version/fallback و خطا.
- ۱۷۴ Architecture Tests: PersistenceEnforcementTests (138، شامل OPP010/013–017)، IdempotencyConstraintModelTests (1)، CommandPersistenceTests (20)، CustomersCompositionTests (15). قرارداد typed collection و انحصار preflight در VendorBranch import بررسی شد؛ Analyzer موجود bypass raw batch را رد کرد و قاعده ضعیف نشد.
- ۱۱ Integration Tests واقعی Customers: دو تست جدید Perf02 (SQL budget/collation/legacy/result/duplicate/invalid evidence/plan و رقابت commit/rollback)، ۷ تست IDEM-04، یک VendorBranch import و یک تست مالکیت Import applock. یک تست IndependentIdempotencyModuleTests نیز روی دو Module marker با schema/Database مستقل، batch و typed result storage قبلی را بدون تغییر business effect تأیید کرد.
- جمع تست‌های متمرکز متمایز: ۳۰۵ پاس، ۰ شکست، ۰ Skip. سه اجرای harness جداگانه (۲ اجرای A/B و یک concurrency)، ۱۳۲ سناریوی اندازه‌گیری‌شده. دو assertion معماری قبلی که API جدید را نمی‌شناختند به شکل سخت‌گیرانه به قرارداد collection typed و منع scalar مستقیم در Handler تغییر یافتند و اجرای نهایی پاس شد؛ دو تلاش اولیه با filter نامعتبر صفر تست انتخاب کردند و جزو تعداد تست‌ها نیستند.
- **رگرسیون IDEM-PERF-01 در ترکیب فعلی PASS:** ۷۲/۷۲ سناریو برای Customer/Store/Vendor (۲۴/۲۴ هرکدام)، ۲۰۰ و ۱۰۰۰ آیتم، ۱/۲/۴ درخواست هم‌زمان در حالت independent، identical، conflicting و overlap؛ صفر درخواست شکست‌خورده، صفر deadlock اندازه‌گیری‌شده، صفر receipt ناتمام و صفر اثر تکراری خارج از قرارداد هر سناریو. مالکیت قفل و آزادسازی روی commit و rollback نیز روی دو اتصال واقعی اجرا شد. این پذیرش مربوط به ترکیب فعلی کد و بار مشخص است، نه تضمین عدم deadlock در تمام workloadهای Production. fixture متعارض Vendor نسبت به آزمایش تاریخی نهایی01A تصحیح شده تا هر دو payload در صورت اول‌رسیدن قانونی باشند.
- شواهد کامل هم‌زمانی: [idem-perf-02-concurrency-results.csv](idem-perf-02-concurrency-results.csv)؛ raw `%TEMP%/OrderPro-Perf02-concurrency-39ef67947f7b4f809da51fcde4397bd1`. صفر XE drop و صفر DB موقت باقی‌مانده. همه کانتینرهای متعلق به این تسک حذف شدند. RabbitMQ به علت تغییر صرفاً SQL/Business Idempotency و نبود event جدید خارج از محدوده بود.
- پیشنهاد بعدی: اصلاح replay allocation/DetectChanges در ReserveCoreAsync (IDEM-PERF-03)، بدون حذف reservation یا دست زدن به قفل؛ سپس Batch Reservation با A/B مستقل.

## فایل‌های متعلق به تغییر این تسک

- BuildingBlocks Application/Idempotency: IBusinessIdempotency.cs، GenericBusinessIdempotency.cs، IBusinessIdempotencyStore.cs، IdempotencyInspectionBatch.cs (جدید)، IdempotencyExecution.cs، IdempotencyStorage.cs.
- BuildingBlocks Infrastructure/Messaging/Unified: ModuleIdempotencyStore.cs، BusinessIdempotencyRegistration.cs.
- Customers Application: ImportStoreVendorBranchesCommandHandler.cs (فقط preflight؛ تغییر قفل از قبل موجود).
- آزمون‌ها: GenericIdempotencyExecutorTests.cs، TypedIdempotencyExecutorTests.cs، CustomersOperationGoldenTests.cs، IdempotencyPreflightTests.cs، PersistenceEnforcementTests.cs، CommandPersistenceTests.cs، Idem07AtomicitySqlTests.cs، IdemPerf02BatchInspectionSqlTests.cs (جدید)، IdemFinal01AImportBenchmark.cs (ابزار موجود)، IndependentIdempotencyModuleTests.cs (تست عمومی).
- مستندات: business-idempotency.md، این گزارش و دو CSV نتایج. تغییرات اولیه سایر فایل‌های User حفظ شدند. HEAD تغییر نکرد، نه commit/push/merge/deploy و نه Migration انجام شد.
