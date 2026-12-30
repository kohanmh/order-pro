# IDEM-PERF-03 — رزرو گروهی قطعی در Customers

خط مبنا باینری Release قبل از رزرو گروهی، روی `fix/agents` در `13a3d77e` با تغییرات محلی PERF-01، PERF-02، PERF-03A، PERF-04 و PERF-05 است. کد مرجع مقایسه برای اجرای تکرارها از همان باینری کپی شد. گزارش‌های تاریخی برای روند کلی هستند و مبنای انتساب اثر به Batch Reservation نیستند.

## معماری و رفتار

- `GenericBusinessIdempotency.ExecuteBatchAsync` تعریف‌های نوع‌دار Customers را می‌گیرد. callback ثبت اثر و observer نتیجه هر آیتم را به‌ترتیب اجرا می‌کند تا claim کد مشتری و جفت مشتری/کد فروشگاه پس از Replay هم مانند مسیر تکی اعمال شود.
- `ModuleIdempotencyStore.ReserveBatchAsync` در تراکنش جاری و روی اتصال Write، ورودی پارامتری OPENJSON را با ordinal و ID کاندید دریافت می‌کند. جدول موقت از ستون‌های مدل پایدار نوع و collation می‌گیرد. SQL با `ROW_NUMBER` نخستین هویت معادل را تعیین می‌کند و با `UPDLOCK,HOLDLOCK` و seek روی ایندکس یکتا هویت را رزرو می‌کند. `OUTPUT inserted.Id` مالکیت را ثابت می‌کند. SQL تصمیم payload یا نسخهٔ رسید را نمی‌گیرد.
- اگر نخستین آیتم رد شود، فقط رزرو ناتمام متعلق به همان تلاش حذف می‌شود. آیتم‌های تکراری بعدی پس از نتیجهٔ اول رسید را دوباره بررسی می‌کنند. Replay موقت فقط در همان batch و همان تراکنش قابل استفاده است. SQL alias را در مرز دو batch هم بر اساس هویت ذخیره‌شده حل می‌کند.
- سقف فیزیکی ۵۰۰ است. Customers و Stores هنوز در تراکنش‌های ۲۰۰ آیتمی کار می‌کنند. Vendor یک تراکنش دارد و preflight Pricing و app lock باقی مانده‌اند. مالک موجود، rollback و retry را انجام می‌دهد. Completion فعلی `CompleteVersioned` حفظ شده است.
- مسیرهای scalar و preflight قرارداد خود را حفظ می‌کنند. API گروهی برای تعریف‌های مستقل است. تعریف‌های تاریخی، RecordId صریح، یا callback بازیابی به مسیرهای موجود تعلق دارند. هیچ schema، migration، قرارداد کسب‌وکار یا ماژول دیگری تغییر نکرد.
- این تغییر تعداد فرمان‌ها را برای کلیدهای distinct معتبر محدود می‌کند. کلید تکراری ممکن است scalar fallback داشته باشد و آیتم ناموفق ممکن است فرمان حذف رزرو داشته باشد. Batch Completion، round-tripهای EF و خواندن‌های کسب‌وکار خارج از بودجهٔ رزرو هستند.

## SQL Server ایزوله

در مقایسهٔ اصلی، برای هر نسخه ۱۲۶ نمونه از سه عملیات در اندازه‌های ۲۰۰، ۲۰۱، ۵۰۰، ۵۰۱، ۱۰۰۰ و ۵۰۰۰ اجرا شد. سناریوها fresh، replay، conflict، mixed، duplicate، partial و archive بودند. همهٔ ۲۵۲ نمونه بررسی وضعیت ذخیره‌شده را گذراندند. سنجه‌های شمار فرمان از SqlClient و CPU و logical reads کل درخواست‌ها از Extended Events هستند.

| عملیات، ۵۰۰۰ fresh | فرمان رزرو تکی | فرمان رزرو گروهی | کاهش |
|---|---:|---:|---:|
| ImportCustomers | ۵۰۰۰ | ۲۵ | ۹۹٫۵٪ |
| ImportStores | ۵۰۰۰ | ۲۵ | ۹۹٫۵٪ |
| ImportStoreVendorBranches | ۵۰۰۰ | ۱۰ | ۹۹٫۸٪ |

گیت هم‌زمانی ۷۲ نمونه را روی دو اندازهٔ ۲۰۰ و ۱۰۰۰، سه سطح ۱/۲/۴ درخواست و چهار حالت independent/identical/conflicting/overlap اجرا کرد. ۷۲ نمونه موفق، صفر deadlock و صفر درخواست شکست‌خورده ثبت شد. در این گیت، حداکثر افزایش شمارندهٔ انتظار قفل SQL برای یک نمونه 5510 میلی‌ثانیه بود. این مقدار مجموع انتظارها در SQL است و با زمان پاسخ یک درخواست برابر نیست.

طرح واقعی SQL برای ۵۰۰ کاندید و ایندکس از پیش پرشده ثبت شد. مرحلهٔ رزرو روی ایندکس یکتای هویت و بازخوانی رسید روی کلید اصلی seek دارند. sort و scan روی جدول‌های موقت دیده می‌شود. تست طرح اجرا هر scan روی خود IdempotencyRecords را رد می‌کند. از آزمایش رفتار SQL روی collation پیش‌فرض fixture نتیجه‌گیری شده است. برابری alias در SQL بر اساس collation ستون‌های رسید تصمیم‌گیری می‌شود.


## فایل‌های تغییرکرده برای این تسک

- BuildingBlocks Application: `IBusinessIdempotency.cs`، `IBusinessIdempotencyStore.cs` و `GenericBusinessIdempotency.cs`.
- BuildingBlocks Infrastructure: `ModuleIdempotencyStore.cs` و `BusinessIdempotencyRegistration.cs`.
- Customers Application: `ImportCustomersCommandHandler.cs`، `ImportStoresCommandHandler.cs` و `ImportStoreVendorBranchesCommandHandler.cs`.
- Customers tests: `CommandPersistenceTests.cs`، `GenericIdempotencyExecutorTests.cs`، `Perf04VendorBranchImportTests.cs`، `IdemPerf03BatchReservationSqlTests.cs`، `IdemPerf05ImportReplaySqlTests.cs`، `IdemFinal01AImportBenchmark.cs` و ثبت‌های fixture در `CustomersCommandPersistenceSqlTests.cs`، `CustomersHttpDirectorySqlTests.cs`، `CustomersHttpProfileSqlTests.cs`، `CustomersScopeFixSqlTests.cs` ، `CustomersVendorAndAccessQueryCoverageSqlTests.cs` و `StoreRegistrationSqlTests.cs`.
- Harness: `Run-ImportBenchmark.ps1` و `Summarize-ImportBenchmark.ps1`.
- مستندات و شواهد: `business-idempotency.md`، این گزارش، [گزارش نهایی](idem-perf-06-import-final-acceptance.md)، سه CSV و طرح واقعی SQL.

## تکمیل پوشش مرز batch و chunk

سه تست SQL Server ایزوله به [IdemPerf03BatchReservationSqlTests.cs](../tests/OrderPro.Modules.Customers.IntegrationTests/IdemPerf03BatchReservationSqlTests.cs) اضافه شد. اندیس‌ها از صفر شروع می‌شوند.

| مسیر | مرز | نتیجهٔ تأییدشده |
|---|---|---|
| `ExecuteBatchAsync` | ۴۹۹ → ۵۰۰ | آیتم اول رد شد و کلید معادل با fingerprint اصلاح‌شده در فرمان دوم موفق شد. rollback هر دو batch را پاک کرد. تلاش مجدد در تراکنش تازه یک اثر اصلاح‌شده و ۵۰۰ رسید کامل ثبت کرد. |
| `ImportCustomers` از MediatR | ۱۹۹ → ۲۰۰ | کد مشتری تکراری رد شد. کلید معادل با کد و نام اصلاح‌شده در تراکنش دوم ثبت شد. |
| `ImportStores` از MediatR | ۱۹۹ → ۲۰۰ | مالک ناموجود رد شد. کلید معادل با مالک و نام اصلاح‌شده در تراکنش دوم ثبت شد. |

در دو Import، شمارش فرمان SQL و رویداد تراکنش هر دو مقدار ۲ را نشان دادند. خواندن مستقل، ثبت دقیق کلید اصلاح‌شده، fingerprint نسخهٔ ۲، یک رسید کامل برای alias و ۲۰۰ رکورد کسب‌وکار را تأیید کرد. Replay آیتم اصلاح‌شده رسید و RowVersion را حفظ کرد و تکرار payload مردود خطای تعارض داد.

بیلد Debug راهکار با صفر خطا و هشدار و اجرای فیلتر `*CustomersCommandPersistenceSqlTests.Perf03_*` با ۱۰ پاس، صفر شکست و صفر Skip کامل شد. SQL Server موقت پیش از حذف کانتینر، صفر پایگاه کاربر باقی‌مانده گزارش کرد.
