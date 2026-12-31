# IDEM-MIG-PRICE-01 — مهاجرت Business Idempotency پرایسینگ

وضعیت **PASS**. شاخهٔ `fix/agents`، مبنای `6e912e16`. مهاجرت ۱۲ مسیر کلیددار Pricing به `IBusinessIdempotency<PricingWriteModule>` و `GenericBusinessIdempotency` در همان تراکنش `PricingUnitOfWork` انجام شد. `PricingOperations` تعریف نوع‌دار و فیلدهای اثرانگشت را مشخص می‌کند. `PricingIdempotencyPolicy` هویت و خطاهای Pricing را تعیین می‌کند. Store، تطبیق اثرانگشت، رزرو، بازپخش و تکمیل از BuildingBlocks موجود می‌آیند.

## فهرست ۱۷ عملیات

| گروه | عملیات | رسید و رفتار |
| --- | --- | --- |
| Vendor | `CreateVendor`، `UpdateVendor`، `ArchiveVendor` | سه رسید نسخهٔ ۱. ساخت شناسه را بازمی‌گرداند. |
| Vendor Branch | `CreateVendorBranch`، `UpdateVendorBranch`، `ArchiveVendorBranch` | سه رسید نسخهٔ ۱. نرمال‌سازی فهرست روش‌های پرداخت و ارسال حفظ شد. |
| Vendor Product | `CreateVendorProduct`، `UpdateVendorProduct`، `ArchiveVendorProduct` | سه رسید نسخهٔ ۱ و Outbox رویدادهای موجود. |
| Vendor Price | `CreateVendorPrice`، `UpdateVendorPrice`، `SetVendorPriceActivation` | سه رسید نسخهٔ ۱ و تاریخچهٔ قیمت در تراکنش خود عملیات. |
| Import | `ImportVendorProducts`، `ImportVendorPrices` | Upsert، Update و Archive بر اساس شناسهٔ موجود و قواعد هر ردیف. اعتبارسنجی کلید ورودی پابرجاست. پردازش قبلی این کلیدها را به رسید مستقل تبدیل نمی‌کرد. |
| پوشش شعبه | `SaveBranchCoverage` | تصمیم بر مبنای وضعیت و RowVersion موجود، بدون رسید Business Idempotency. |
| فایل | `UploadFile`، `DeleteTempFile` | اثر در ذخیره‌ساز، بدون رسید SQL. |

چهار فرمان Create شناسهٔ ذخیره‌شده را بازمی‌گردانند. هشت فرمان Update، Archive و Activation همان نتیجهٔ بدون بدنه را برمی‌گردانند و شناسهٔ منبع را به‌عنوان گواه تکمیل نگه می‌دارند. Importهای Pricing برای Batch Reservation واجد شرایط نیستند، چون مسیر قبلی رزرو Business Idempotency سطری نداشت. مهاجرت برای آن‌ها کلید، مرحله یا تراکنش تازه تعریف نمی‌کند.

## سازگاری رسید، Actor و مجوز

- هویت ذخیره‌شده `pricing-mutation / global / key.Trim()` است. کلیدها همچنان در سطح ماژول مشترک‌اند. اعتبارسنجی ورودی سقف ۱۶۰ واحد UTF-16 را حفظ می‌کند و SQL Server مقایسهٔ کلید را با collation پایگاه انجام می‌دهد.
- نسخهٔ اثرانگشت فعلی `v2:` و اثرانگشت قدیمی V1 مبتنی بر فیلدهای جداشده، به‌ترتیب سابق پذیرفته می‌شوند. ورودی‌های واقعی هر ۱۲ Handler در کامیت مبنا اجرا و خروجی با cultureهای invariant و `fa-IR` ثبت شد. کد جدید همان اثرانگشت فعلی و نامزد تاریخی را تولید می‌کند.
- رسیدهای تاریخی V1 و V2 همچنان قالب نتیجهٔ نسخهٔ ۱ و شناسهٔ منبع دارند. دادهٔ قدیمی و payload موجود روی Replay بازنویسی نمی‌شود. رسید ناتمام و نسخهٔ نتیجهٔ بدون پشتیبانی باعث تعارض می‌شوند. رسید جدید زمان تکمیل را مانند قبل ثبت می‌کند و payload تازه‌ای ذخیره نمی‌کند.
- `CreateVendorPrice` مانند نسخهٔ مبنا `CreatedByUserId` را در اثرانگشت نگه می‌دارد. در HTTP، این مقدار از Actor درخواست گرفته می‌شود. `UpdateVendorPrice` و `SetVendorPriceActivation`، `ActorUserId` را برای تاریخچهٔ قیمت مصرف می‌کنند. اثرانگشت قبلی این دو فرمان و سایر فرمان‌های کلیددار، Actor را در هویت رسید لحاظ نمی‌کرد.
- مجوزهای HTTP و جای بررسی `EnsurePricingScopeAsync` در عملیات تازه حفظ شد. در دو مسیر دارای بررسی scope، رزرو و تصمیم Replay همانند مبنا پیش از اجرای callback و بررسی scope اتفاق می‌افتد. رسید فاقد شاهد Actor، مالک اولیه را اثبات نمی‌کند. تغییر سیاست این مسیرها نیازمند تصمیم مستقل دربارهٔ Replay و مالکیت رسید تاریخی است.
- اعتبارسنجی RowVersion، خواندن PublicApi، ثبت Outbox و ترتیب انتقال فایل پس از commit در همان مسیر قبلی مانده‌اند.

## پوشش و شواهد

- [بردارهای ثبت‌شده از نسخهٔ مبنا](../tests/Shared/PricingReceiptVectors.cs) و [آزمون Unit هر ۱۲ مسیر](../tests/OrderPro.Modules.Pricing.UnitTests/PricingIdempotencyGoldenTests.cs).
- [آزمون SQL رسید تاریخی](../tests/OrderPro.Modules.Pricing.IntegrationTests/PricingIdempotencyCompatibilitySqlTests.cs) با ۳۶ رسید پاس شد. برای هر فرمان نسخهٔ فعلی و دو پروفایل V1 با MediatR واقعی، تعارض payload، رفتار Actor در عملیات قیمت، کلید هم‌ارز SQL، ثبات ستون‌های رسید و ثبات داده و Outbox تأیید شد.
- [مسیر عملیاتی SQL و RabbitMQ](../tests/OrderPro.Modules.Pricing.IntegrationTests/PricingProviderSqlTests.cs) عملیات تازه، به‌روزرسانی، آرشیو، رقابت کلید، خطای RowVersion، شکست و لغو پس از نوشتن، اجرای دوباره و نتیجهٔ واقعی Outbox Pricing و Inbox کاتالوگ را تأیید کرد. پس از rollback داده، رسید، Outbox و Inbox مربوطه خالی بودند. پس از اجرای دوباره، یک اثر و یک رسید ثبت شد. شش رویداد Create، Update و Archive از Pricing به Inbox و projection کاتالوگ رسیدند.
- [آزمون مرز اسمبلی و DI](../tests/OrderPro.Modules.Pricing.ArchitectureTests/Layers/PricingPersistenceBoundaryTests.cs) و [آزمون‌های OPP010 و OPP013 تا OPP017](../tests/OrderPro.Modules.Pricing.ArchitectureTests/Layers/PricingPersistenceAnalyzerTests.cs) مستقل از SQL، ساختار ثبت و نمونه‌های مجاز و غیرمجاز را بررسی می‌کنند. ظرفیت ستون‌ها هم از مدل EF و هم از SQL واقعی بررسی می‌شود.

| پروژه | پاس | شکست | Skip |
| --- | ---: | ---: | ---: |
| Unit | ۴۵ | ۰ | ۰ |
| Architecture | ۴۲ | ۰ | ۰ |
| Contract | ۹ | ۰ | ۰ |
| Integration | ۱۹ | ۰ | ۰ |
| مجموع | ۱۱۵ | ۰ | ۰ |

`dotnet build OrderPro.slnx -c Debug --no-restore` با صفر خطا و هشدار تکمیل شد. هر چهار پروژه با `dotnet test --project … -c Debug --no-build` اجرا شدند. برای تکرار Integration، `ORDERPRO_PRICING_TEST_SQL` و `ORDERPRO_PRICING_TEST_RABBITMQ` را به SQL Server و RabbitMQ اختصاصی loopback بدهید. تست‌ها پایگاه‌های دادهٔ یکتا و حساب‌های Read و Write را جداگانه می‌سازند. حساب Read عملیات INSERT، UPDATE و DELETE را با خطای 229 رد کرد. شواهد اجرای SQL Server 2022 و RabbitMQ 4.1 برای محیط ایزوله است. مجوزهای HTTP از سورس و مجموعهٔ Contract مرور شدند و این اجرا به‌صورت پذیرش محیط مستقر یا ماتریس همهٔ مجوزهای HTTP محسوب نمی‌شود.

پیش از حذف کانتینرها، SQL Server مقدار `RemainingUserDatabases = 0` و `RemainingFixtureLogins = 0` گزارش کرد. RabbitMQ با volumeهای اختصاصی حذف شد. هیچ کانتینر، volume یا شبکهٔ اختصاصی این اجرا باقی نماند. مقایسهٔ SHA-256 فایل‌ها تأیید کرد که ۷۴ تغییر محلی Catalog هنگام مهاجرت Pricing دست‌نخورده ماندند.

## فایل‌های تغییرکرده

- Application شامل ۱۲ Handler، ۱۴ Validator، `PricingOperations`، `PricingIdempotencyPolicy` و حذف سازندهٔ مستقیم درخواست رسید.
- Infrastructure و تنظیمات شامل ثبت policy در `PricingInfrastructure.cs` و فعال‌سازی analyzer با نام دقیق دو مالک در `PricingPersistence.globalconfig`.
- Unit، Architecture و Integration شامل بردارهای ثابت، آزمون رسیدهای تاریخی و گسترش آزمون تراکنش و پیام‌رسانی.
