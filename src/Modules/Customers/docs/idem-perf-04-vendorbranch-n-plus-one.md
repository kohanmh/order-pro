# IDEM-PERF-04 — حذف N+1 در ImportStoreVendorBranches

## محدوده و مبنا

شاخه واقعی `fix/agents`، HEAD `13a3d77e03c0e1ac1554b23916c192cdfa7db0d2`. قبل از تغییر Production، Build و بنچمارک ۳۹ نمونه روی همان Working Tree اجرا شد. PERF-01 (قفل transaction-owned)، PERF-02 (Batch Inspection) و PERF-03A (حذف DetectChanges تکراری) در baseline و candidate فعال و یکسان بودند. Batch Reservation (PERF-03 اصلی) هنوز پیاده نشده؛ در این تسک عمداً به آن دست زده نشد. همه تغییرات قبلی کاربر حفظ شدند. فقط سه فایل Production در Customers تغییر کردند؛ هیچ تغییر Production در BuildingBlocks، Migration، Schema، Index، PublicApi، isolation، Retry، Commit، Push، Merge یا Deploy انجام نشد.

## علت و راه‌حل

قبلاً StageAsync بعد از دریافت mappingهای tracked بر اساس Id و زوج StoreId/VendorBranchId و GetExistingIdsAsync، برای هر StoreId موجود، ListVendorBranchesAsync را جداگانه await می‌کرد. این خواندن NoTracking بود ولی تمام فیلدهای Entity، از جمله Id و VendorBranchId، را materialize می‌کرد؛ Dictionary byStoreVendor تنها برای وجود زوج/حذف/افزودن استفاده می‌شد، نه برای دسترسی به Entity. برای ۵۰۰۰ فروشگاه موجود ۵۰۰۰ query اضافی داشتیم؛ کل خواندن mapping در اجرای واقعی ۵۰۰۲ (دو lookup ضروری + N). تک‌فروشگاه در همان بار فقط ۳ query داشت.

- `IStoreCommandRepository.ListVendorKeysByStoreIdsAsync` لیست compact از (StoreId, VendorId) را برمی‌گرداند. StoreCommandRepository از ProjectRelatedAsync در GenericCommandRepository استفاده می‌کند که NoTracking است؛ Store IDs deduplicate می‌شوند و برای ورودی خالی صفر SQL؛ CancellationToken منتقل می‌شود. `EF.Parameter(ids).Contains(mapping.StoreId)` در EF Core 10.0.11، یک پارامتر JSON تولید می‌کند. هیچ SQL خام یا DbContext در Application و هیچ تغییر مشترک BuildingBlocks لازم نشد.
- StageAsync همان جریان قبلی از lookupهای tracked byId/byPair و GetExistingIdsAsync را دارد؛ فقط eligibleStoreIds (اشتراک شناسه درخواست و موجود) یکجا به repository ارسال می‌شود. `HashSet<(Guid StoreId, Guid VendorId)>` جای Dictionary entity را گرفت. Archive و Upsert همان کلیدها را حذف و اضافه می‌کنند. ترتیب item، precedence خطاها، claimedPairs، stagedIndexes و رفتار partial success/replay/conflict/receipt ثابت ماند.
- byId/byPair با queryهای موجود نگه داشته شد: mapping Id ممکن است مربوط به Store متفاوت باشد و برای Archive باید Entity tracked واقعی را به Remove بدهیم. یکی‌کردن این خواندن‌ها با projection ممکن بود semantic و tracking را تغییر دهد. byPair قدیمی از دو collection و فیلتر دقیق pair در حافظه استفاده می‌کند؛ over-fetch احتمالی آن از قبل موجود است و خارج از این تغییر است. برای uniqueness فقط دو GUID دریافت می‌شود، نه entity کامل یا ستون‌های غیرضروری. Cardinality خیلی بالای فروشگاه هنوز هزینه انتقال کلیدها دارد، نه خواندن کامل entities.
- Pricing PublicApi و Batch Inspection بیرون transaction و app lock، Reserve authoritative داخل Serializable، lock قبل از Stage، UnitOfWork مالک save/commit و retry قبلی محفوظ. Scalar ListVendorBranchesAsync باقی ماند چون MapStoreVendorBranchCommandHandler مصرف‌کننده آن است.
- یک نکته مستقل: در ApplyUpsert قبلی claimedPairs قبل از کنترل StoreId/VendorId اضافه می‌شود؛ پس item ردشده به دلیل uniqueness ممکن است همان pair را برای item اصلاحی بعدی در همان درخواست claim کرده باشد. این رفتار قبلی دست‌نخورده ماند و هر تغییر احتمالی نیازمند تصمیم بیزینسی جداست.

## SQL واقعی، بودجه هدف و پلان

SQL مشاهده‌شده با یک پارامتر:

```sql
SELECT [s].[StoreId], [s].[VendorId]
FROM [customers].[StoreVendorBranches] AS [s]
WHERE [s].[StoreId] IN (
    SELECT [i].[value]
    FROM OPENJSON(@ids) WITH ([value] uniqueidentifier '$') AS [i]
)
```

تست مستقیم روی SQL Server واقعی با ۵۰۰۳ فروشگاه و mappingهای موجود (۵۰۰۱ association در ۵۰۰۰ فروشگاه هدف، یک association در فروشگاه نامرتبط)، تعداد ۰/۱/۱۰/۱۰۰/۲۰۰/۵۰۰/۱۰۰۰/۵۰۰۰ store را اندازه‌گیری کرد: به ترتیب ۰/۱/۱/۱/۱/۱/۱/۱ دستور SQL. Duplicate IDs نتیجه تکراری ایجاد نکرد؛ Store ناموجود و Store بدون mapping خروجی نداشت؛ شناسه نامرتبط load نشد. Tracker هیچ StoreVendorBranch از این projection نداشت. فراخوانی ۵۰۰۰ بار متد scalar قبلی در همان fixture و همان write transaction مستقیماً ۵۰۰۰ command اندازه‌گیری شد و مجموعه کلیدهای دو مسیر برابر بود. در benchmark قدیمی تعداد هدف از کل measured mapping reads منهای دو lookup ثابت استخراج می‌شود؛ در candidate مستقیماً از SQLClient DiagnosticListener دسته‌بندی شده است.

پلان واقعی ۵۰۰۰ ورودی (نه پلان تخمینی): OPENJSON برآورد ۵۰ و Actual ۵۰۰۰؛ Sort و Nested Loops و Index Seek روی `IX_StoreVendorBranches_StoreId_VendorId`، ۵۰۰۰ اجرای seek، ۵۰۰۱ ردیف خروجی و ۱۰۱۳۰ logical reads همان operator. این seek پوشش‌دهنده projection است و implicit conversion مانع seek مشاهده نشد. پلان scalar اصلی برای فروشگاه دارای دو mapping، seek روی همان index (۲ reads) + Clustered Index Seek/Key Lookup روی PK (۴ reads برای دو lookup) داشت. مدل فعلی PK(Id)، Index(StoreId) و Unique Index(StoreId,VendorId) دارد. ایندکس زوج StoreId/VendorBranchId جدا تعریف نشده، با توجه به اینکه تغییر آن در محدوده نیست و گلوگاه مورد نظر برطرف شد index جدید پیشنهاد اجرایی نمی‌شود. برآورد کمتر OPENJSON مشاهده شد؛ بار production و lock escalation مستقل در این اندازه‌گیری ثبت نشده‌اند.

## بنچمارک واقعی قبل/بعد

SQL Server 2022 Developer در کانتینرهای موقت متوالی، Release، ۱۷ Migration، compatibility 160، RCSI روشن و Serializable write transaction. Synthetic data، fake Pricing و harness IDEM-FINAL-01A همسان. برای Fresh تک‌فروشگاه با چندین Vendor و Distinct فروشگاه هر اندازه سه تکرار؛ برای هفت سناریوی تکمیلی یک تکرار در هر اندازه. تازه/Existing/Full replay/Mixed/Archive/Conflict اندازه ۲۰۰، ۱۰۰۰، ۵۰۰۰. مجموع ۳۹ قبل و ۳۹ بعد، هر ۷۸ verified. Warm-up/seed/cleanup بیرون interval. میانه برای سه تکرار؛ سایر ردیف‌ها مشاهده یک اجرای همسان نه ضمانت Production. Allocation تجمعی process و نه retained RAM، XE برای logical reads/CPU request، round trips از driver. مجموع lock waits ثبت شده است اما مدت انتظار خاص sp_getapplock و lock escalation به‌صورت جداگانه instrument نشده‌اند.

| تعداد | سناریو | زمان قبل → بعد (ms) | نرخ قبل → بعد (item/s) | mapping SQL قبل → بعد | کل رفت و برگشت قبل → بعد |
|---:|---|---:|---:|---:|---:|
| 200 | fresh | 284.9 → 256.6 | 702.1 → 779.6 | 3 → 3 | 219 → 219 |
| 200 | distinct | 497 → 267.6 | 402.4 → 747.4 | 202 → 3 | 418 → 219 |
| 200 | existing | 392.4 → 387.6 | 509.7 → 516 | 3 → 3 | 214 → 214 |
| 200 | distinct-existing | 542.9 → 358.3 | 368.4 → 558.2 | 202 → 3 | 413 → 214 |
| 200 | distinct-replay | 493.8 → 330 | 405 → 606 | 202 → 3 | 407 → 208 |
| 200 | mixed | 256.4 → 304.1 | 779.9 → 657.7 | 3 → 3 | 214 → 214 |
| 200 | archive | 375 → 344.6 | 533.3 → 580.3 | 3 → 3 | 218 → 218 |
| 200 | archiveMixed | 592.5 → 289.4 | 337.6 → 691.1 | 3 → 3 | 219 → 219 |
| 200 | conflict | 372.1 → 286.4 | 537.5 → 698.4 | 3 → 3 | 208 → 208 |
| 1000 | fresh | 925.7 → 893.7 | 1080.3 → 1118.9 | 3 → 3 | 1058 → 1058 |
| 1000 | distinct | 2020.4 → 1037.5 | 494.9 → 963.9 | 1002 → 3 | 2057 → 1058 |
| 1000 | existing | 1146.6 → 1217.1 | 872.2 → 821.7 | 3 → 3 | 1034 → 1034 |
| 1000 | distinct-existing | 2003.7 → 1237.1 | 499.1 → 808.4 | 1002 → 3 | 2033 → 1034 |
| 1000 | distinct-replay | 1977.2 → 1177.2 | 505.8 → 849.5 | 1002 → 3 | 2008 → 1009 |
| 1000 | mixed | 1037.7 → 1195.6 | 963.7 → 836.4 | 3 → 3 | 1034 → 1034 |
| 1000 | archive | 1188.8 → 1241 | 841.2 → 805.8 | 3 → 3 | 1056 → 1056 |
| 1000 | archiveMixed | 1208.2 → 1239.1 | 827.7 → 807.1 | 3 → 3 | 1057 → 1057 |
| 1000 | conflict | 899.5 → 987 | 1111.7 → 1013.2 | 3 → 3 | 1009 → 1009 |
| 5000 | fresh | 4482.1 → 4664.4 | 1115.6 → 1071.9 | 3 → 3 | 5257 → 5257 |
| 5000 | distinct | 14348.7 → 4550.8 | 348.5 → 1098.7 | 5002 → 3 | 10256 → 5257 |
| 5000 | existing | 4313.5 → 4483.6 | 1159.1 → 1115.2 | 3 → 3 | 5138 → 5138 |
| 5000 | distinct-existing | 13915.5 → 10158.1 | 359.3 → 492.2 | 5002 → 3 | 10137 → 5138 |
| 5000 | distinct-replay | 13156.6 → 9506.6 | 380 → 526 | 5002 → 3 | 10016 → 5017 |
| 5000 | mixed | 8352 → 8221.6 | 598.7 → 608.2 | 3 → 3 | 5138 → 5138 |
| 5000 | archive | 4581.3 → 4613.4 | 1091.4 → 1083.8 | 3 → 3 | 5247 → 5247 |
| 5000 | archiveMixed | 9161.8 → 8350.9 | 545.7 → 598.7 | 3 → 3 | 5252 → 5252 |
| 5000 | conflict | 3707.3 → 3673.6 | 1348.7 → 1361.1 | 3 → 3 | 5017 → 5017 |

| سناریوی ۵۰۰۰ | SQL logical reads قبل → بعد | allocation (MiB) قبل → بعد | transaction duration (ms) قبل → بعد | Peak tracked قبل → بعد | Pricing قبل → بعد |
|---|---:|---:|---:|---:|---:|
| fresh | 105710 → 105762 | 204.1 → 203.5 | 4442.2 → 4592 | 10000 → 10000 | 1 → 1 |
| distinct | 553421 → 114971 | 278.8 → 210.9 | 14290.1 → 4495.5 | 10000 → 10000 | 1 → 1 |
| existing | 101563 → 101397 | 179.9 → 179.8 | 4236.3 → 4389.8 | 10000 → 10000 | 1 → 1 |
| distinct-existing | 155437 → 143057 | 254.7 → 187 | 13848.8 → 10102.2 | 10000 → 10000 | 1 → 1 |
| distinct-replay | 122604 → 112600 | 209.1 → 141.3 | 13076.8 → 9430.9 | 5000 → 5000 | 0 → 0 |
| mixed | 543275 → 545080 | 168.9 → 168.8 | 8296 → 8157.5 | 7500 → 7500 | 1 → 1 |
| archive | 121639 → 119944 | 192.7 → 192.5 | 4575.3 → 4607.6 | 10000 → 10000 | 0 → 0 |
| archiveMixed | 569441 → 568150 | 207.3 → 207.5 | 9131.2 → 8321.4 | 10000 → 10000 | 1 → 1 |
| conflict | 72497 → 72474 | 133.6 → 133.3 | 3637.4 → 3601.4 | 5000 → 5000 | 0 → 0 |

### نتیجه کلیدی

برای ۵۰۰۰ فروشگاه متمایز Fresh: target ۵۰۰۰ → ۱ (۹۹٫۹۸٪ کاهش)، کل mapping SQL ۵۰۰۲ → ۳ (۹۹٫۹۴٪ کاهش). کل SQL client round trips ۱۰۲۵۶ → ۵۲۵۷، یعنی ۴۹۹۹ کمتر؛ زمان میانه ۱۴٫۳۵ → ۴٫۵۵ ثانیه و throughput ۳۴۸٫۵ → ۱۰۹۸٫۷ item/s (۳٫۱۵ برابر). تراکنش ۱۴٫۲۹ → ۴٫۵۰ ثانیه، logical reads ۵۵۳۴۲۱ → ۱۱۴۹۷۱، alloc میانه حدود ۲۷۹ → ۲۱۱ MiB؛ peak tracked ۱۰۰۰۰ ثابت چون business/receipt staging تغییری نکرده. Full committed Replay متمایز نیز بدون Pricing، ۱۰۰۱۶ → ۵۰۱۷ رفت‌وبرگشت. Reserve هنوز ۵۰۰۰ دستور است، Batch Inspection همچنان ۱۰ دستور. Fresh تک‌فروشگاه ۵۰۰۰ حدود ۴٫۴۸ → ۴٫۶۶ ثانیه (حدود ۴٪ کندتر در سه نمونه؛ نوسان و نه بهبود همگانی)، حافظه و تعداد رفت‌وبرگشت تقریباً ثابت. کاهش SQL و بهبود بار distinct اثبات شده، نه نرخ پایدار Production.

## شواهد

- [نتایج همه ۷۸ نمونه](idem-perf-04-vendorbranch-n-plus-one-results.csv)؛ SQL، خواندن منطقی، CPU، allocation، lock wait کل، transaction duration، tracked، DetectChanges، Pricing، receipt/business row counts.
- Baseline main: `%TEMP%/OrderPro-Perf04-baseline-main-1b714ab3bfe5445cb85ee769a3aa4e3b`
- Baseline other: `%TEMP%/OrderPro-Perf04-baseline-other-8716bbfd29c94f839dc98189999c5f08`
- Candidate main: `%TEMP%/OrderPro-Perf04-candidate-main-af3957e5aacc410785f9c4e8eb8a91ee`
- Candidate other: `%TEMP%/OrderPro-Perf04-candidate-other-6d14c9e6fd6743be9ceb04ed7c86bbda`
- Actual plans: `%TEMP%/OrderPro-Perf04-finaltests-e271dd6f429d4ca88f48232e320e8f15/actual-plan.xml` و `actual-plan.scalar.xml`.

## فایل‌های تغییرکرده

Production: IStoreCommandRepository.cs، StoreCommandRepository.cs، ImportStoreVendorBranchesCommandHandler.cs. Tests: Perf04VendorBranchImportTests.cs، IdemPerf04VendorBranchSqlTests.cs، CommandPersistenceTests.cs (یک guard برای ممنوعیت scalar lookup در import)، IdemFinal01AImportBenchmark.cs (افزودن سناریوهای existing/distinct-existing/distinct-replay، capture SQL و count). مستندات این گزارش و CSVها. تست‌های DispatchProxy موجود نیازمند fake جدید Production نبودند. توصیه بعدی: PERF-03 Batch Reservation با معیار مالکیت و سازگاری scalar/batch، نه تغییر مدل بیزینس.


## نتیجه نهایی: PASS در محیط ایزوله

- Build کامل Release هم baseline و هم final: صفر خطا و هشدار. یک تلاش اولیه تست پلان، regex استخراج نام پارامتر را غلط escape کرده بود؛ SQL و بودجه قبلاً پاس شده بودند. Regex اصلاح و پلان واقعی و اجرای نهایی پاس شد.
- ۴۶ Unit (تست جدید handler؛ ۳۹ Validator Contract؛ ۶ IdempotencyKey Validation). ۱۵۹ Architecture (۱۳۸ PersistenceEnforcement و ۲۱ CommandPersistence با guard جدید عدم فراخوانی scalar). ۱۵ Integration SQL واقعی (۵ تست جدید: بودجه/پلان/عدم tracking، ترتیب archive/upsert/replay/conflict، دو failure/cancel در SaveChanges پس از staging، یک تست رقابت store/vendor؛ ۷ IDEM-04، یک VendorBranch mapping قبلی، یک تست قفل transaction، یک تست cancellation همه commandها). مجموع ۲۲۰ تست متمایز موفق، صفر شکست/Skip در اجرای نهایی.
- تست‌های واقعی انتقال readback: rollback برداشت‌های رزرو raw و mappingهای staged در failure/cancellation قبل از commit؛ retry با همان keys موفق؛ دو Store با Vendor یکسان هر دو موفق، یک Store با دو Vendor متفاوت موفق، دو درخواست با یک Store/Vendor و branch متفاوت تنها یک mapping موفق. Idempotency/receipt invariant و عدم اثر تکراری پاس شدند.
- **VerifyConcurrency**: ۷۲/۷۲ سناریو (۲۴/۲۴ هر سه Import، شامل ۲۴ Vendor)، ۲۰۰ و ۱۰۰۰ آیتم، ۱/۲/۴ درخواست موازی independent/identical/conflicting/overlap. صفر deadlock اندازه‌گیری‌شده، صفر failed requests، صفر timeout گزارش‌شده، صفر incomplete غیرمنتظره، نتایج و receipt counts مورد انتظار. قفل application transaction-owned روی commit/rollback پاس شد. Deadlock retry جدیدی ایجاد نشد و در ماتریس به خاطر صفر deadlock فعال نشد.
- ۷۸ نمونه عملکرد + ۷۲ هم‌زمانی = ۱۵۰ سناریوی verified جدا از تست‌های xUnit. همه اجرای SQL ایزوله صفر XE drop و صفر disposable catalog باقی‌مانده داشتند؛ کانتینرهای متعلق به تسک حذف شدند. Production verification خارج از محدوده است.
- [CSV رگرسیون هم‌زمانی](idem-perf-04-vendorbranch-concurrency-results.csv)، raw: `%TEMP%/OrderPro-Perf04-concurrency-6967ad7386a94f458cc9ffffb650cebb`.

تسک بعدی پیشنهادی Batch Reservation است؛ اکنون هم ChangeTracker و هم N+1 مستقل از آن بهینه شده‌اند. در این تسک هیچ تغییر جدید در BuildingBlocks production، schema، migration، API بیزینسی یا commit/push/deploy نداشتیم.
