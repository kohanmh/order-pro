# IDEM-MIG-INV-01 — مهاجرت Business Idempotency موجودی

وضعیت مهاجرت **PASS** است. مبنای مهاجرت شاخهٔ `fix/agents` در `6e912e16` است. Inventory از `IBusinessIdempotency<InventoryWriteModule>`، Executor مشترک و policy محلی استفاده می‌کند. هشت Handler و workflow انتقال مصرف‌کنندهٔ مستقیم Executor هستند. workflow دو فرمان Dispatch و Receive را پوشش می‌دهد.

## فهرست ۳۱ فرمان

| تعداد | فرمان‌ها | مرز ثبت و بازپخش |
| ---: | --- | --- |
| ۳ | `CreateLot`، `SetLotQuality`، `ReleaseReturnLot` | رسید مشترک با نام‌های `create_lot`، `lot_quality` و `release_return_lot`. تغییر کیفیت پیش‌خوانی رسید دارد. آزادسازی تکراری یک لات با کلید تازه می‌تواند بدون ثبت رسید دوم موفق شود. |
| ۲ | `CreatePurchaseReceipt`، `PostPurchaseReceipt` | رسید مشترک `create_receipt` و `post_receipt`. اثر Post شامل موجودی، لات و سطرهای دفتر حرکت است. |
| ۲ | `CreateCycleCount`، `PostCycleCount` | رسید مشترک `create_count` و `post_count`. اصلاح موجودی و اختلاف شمارش در تراکنش فعلی می‌مانند. |
| ۳ | `CreateStockTransfer`، `DispatchStockTransfer`، `ReceiveStockTransfer` | رسید مشترک `create_transfer`، `dispatch_transfer` و `receive_transfer`. هر مرحله یک هویت مستقل دارد. |
| ۳ | `CreateWarehouse`، `UpdateWarehouse`، `ArchiveWarehouse` | قواعد موجود شناسه، کد و وضعیت انبار. |
| ۶ | `CreateStock`، `ArchiveStock`، `AdjustStock`، `IssueStock`، `ReceiveStock`، `TransferStock` | وضعیت و هویت Stock به‌همراه دفتر `StockMovements` در مسیرهای دارای حرکت. کلیدهای پیشونددار موجود حفظ شدند. |
| ۹ | `ReserveStock`، `ReserveOrderStock`، `ReleaseOrderStock`، `CommitReservation`، `ReleaseReservation`، `ExpireReservation`، `CommitOrderItemReservations`، `ReleaseOrderItemReservations`، `ReverseCommittedOrderItem` | کلیدهای رزرو، دفتر حرکت و وضعیت تخصیص. کلیدهای مشتق‌شده از سفارش، آیتم و نوع گذار به رسید جدید تبدیل نمی‌شوند. |
| ۲ | `ExpireReservationsMaintenance`، `QuarantineExpiredLots` | معیارهای وضعیت و تاریخ موجود و اثر دفتر حرکت در مسیر مربوطه. |
| ۱ | `ApplyRouteReturn` | رسید تجاری مستقل `RouteReturnReceipts` و سطرهای برگشت و تخصیص. سازگاری اثرانگشت و padding ستون ثابت حفظ شد. |

۱۰ فرمان دارای رسید مشترک و ۲۱ فرمان دارای وضعیت یا دفتر تجاری موجود هستند. سطرهای اسناد خرید، انتقال و شمارش واحدهای مستقل رزرو نیستند. هر سند یا گذار همان یک کلید قبلی را دارد. هیچ مسیر جدید Batch Reservation یا رسید سطری معرفی نشده است.

## سازگاری و مرزهای فنی

- هویت مشترک همان `OperationName / global / key.Trim()` است. رشته و بزرگی یا کوچکی حروف کلید پس از نرمال‌سازی حفظ می‌شود و SQL Server مقایسه را با collation پایگاه انجام می‌دهد. از هر ۱۰ مسیر در کامیت مبنا، مقادیر V2 و نامزد V1 با cultureهای invariant و `fa-IR` ثبت شد.
- رسیدهای تاریخی نتیجهٔ نسخهٔ ۱ و `ResourceId` را دارند. Create منبع ذخیره‌شده را بازخوانی می‌کند. Post، Dispatch، Receive و تغییر کیفیت همان منبع درخواست را طبق رفتار قبلی بازخوانی می‌کنند. پاسخ سند وضعیت جاری را با `Replayed` قبلی می‌دهد. داده و زمان‌های رسید بازنویسی نمی‌شوند. برای شواهد نامعتبر، رسید ناتمام یا نسخهٔ نتیجهٔ خارج از قالب تاریخی، Executor تعارض برمی‌گرداند.
- دادهٔ Actor در برخی اسناد و تاریخچه‌ها ثبت می‌شود. اثرانگشت هیچ‌کدام از این ۱۰ فرمان به Actor متصل نبود. رسید تاریخی به‌تنهایی مالکیت Actor اولیه را اثبات نمی‌کند. مجوز، ورودی و قواعد فعلی بازپخش حفظ شدند.
- تراکنش Serializable، ترتیب رزرو نسبت به بررسی RowVersion و بارگیری مرجع، خطاهای منبع ناموجود، و جای فراخوانی Catalog حفظ شدند. بازپخش اسناد از منبع موجود در همان تراکنش خوانده می‌شود. ساخت لات مانند قبل پس از commit برای پاسخ داده‌های نمایشی را می‌خواند. منبع و زمان تکمیل از همان اثر کسب‌وکار قبلی می‌آیند.
- کلید درخواست برگشت مسیر همان سقف ۱۴۰ و ستون دفتر حرکت همان سقف ۱۸۰ برای کلیدهای پیشونددار را دارند. تطبیق فیزیکی ستون ۱۸۰ با نماد ظرفیت متعلق به خود `StockMovement` بررسی می‌شود. ستون رسید مشترک ۱۶۰ باقی مانده است.
- برای فعال شدن OPP013 بدون حذف قابلیت‌های قبلی، محافظ append-only رسید به BuildingBlocks منتقل شد و خواندن تاریخچهٔ تکمیل‌شده به یک projection اشتراکی محدود شد. این خواندن فقط با Dapper خواندنی نوع‌دار، در schema مجاز، و بدون دسترسی به اثرانگشت یا payload انجام می‌شود. جست‌وجو با کلید، نام عملیات و دو شناسه و ترتیب زمانی همان عملیات قبلی را نمایش می‌دهد.
- تنها گسترش ظرفیت analyzer به نماد ثبت‌شدهٔ دفتر و همان نوع Entity محدود است. استفاده از همین نماد روی رسید مشترک، مقدار لفظی ۱۸۰ روی دفتر و مسیرهای خام در Application همچنان خطا می‌دهند. overload اعتبارسنجی مشترک حد سخت‌گیرانهٔ قبلی ۱۴۰ را می‌پذیرد و مقدار پیش‌فرض قبلی ۱۶۰ است.

## شواهد قابل تکرار

| پروژه | پاس | شکست | Skip |
| --- | ---: | ---: | ---: |
| Inventory Unit | ۷۴ | ۰ | ۰ |
| Inventory Architecture | ۳۷ | ۰ | ۰ |
| Inventory Contract | ۴ | ۰ | ۰ |
| Inventory Integration | ۵ | ۰ | ۰ |
| مجموع | ۱۲۰ | ۰ | ۰ |

- `dotnet build OrderPro.slnx -c Debug --no-restore` با صفر خطا و هشدار تکمیل شد. چهار پروژهٔ Inventory با `dotnet test --project … -c Debug --no-build` اجرا شدند.
- به‌دلیل تغییر کد مشترک، ۱۴۴ آزمون متمرکز Customers و ۷ آزمون متمرکز از هرکدام از Catalog و Pricing اجرا شدند. هر ۱۵۸ آزمون پاس شدند.
- [بردارهای ثابت](../tests/Shared/InventoryReceiptVectors.cs) با اجرای Handlerهای نسخهٔ مبنا ثبت شدند. [آزمون Unit](../tests/OrderPro.Modules.Inventory.UnitTests/InventoryIdempotencyGoldenTests.cs) از مسیر جدید همان نام، کلید، scope و بایت‌های اثرانگشت را بازخوانی می‌کند.
- [آزمون SQL و RabbitMQ](../tests/OrderPro.Modules.Inventory.IntegrationTests/InventoryProviderSqlTests.cs) از DI و MediatR واقعی استفاده می‌کند. خواندن مستقل، رسید نسخهٔ ۱، تعارض payload، بازپخش اثرانگشت قدیمی، تغییر Actor طبق رفتار موجود، وضعیت و RowVersion سند، رزرو هم‌زمان روی موجودی مشترک و دفتر حرکت را بررسی می‌کند. پیام‌ها از RabbitMQ به Saga واقعی Ordering رسیدند. ذخیرهٔ وضعیت Saga در این fixture درون حافظه است و وضعیت Inbox و Outbox در Inventory از SQL خوانده می‌شود.
- بررسی شکست و لغو پس از نوشتن Post خرید و پیش از commit، به وضعیت رسید، لات، موجودی، دفتر حرکت و RowVersion سند نگاه می‌کند. اجرای دوباره همان کلید از همان مسیر تجاری انجام می‌شود.
- [آزمون‌های معماری](../tests/OrderPro.Modules.Inventory.ArchitectureTests/Layers/InventoryPersistenceAnalyzerTests.cs) الگوهای مجاز، دسترسی خام، نشانگر ماژول نامعتبر، نرمال‌سازی و اعتبارسنجی محلی، ظرفیت دفتر و نسخه‌بندی دستی را بررسی می‌کنند.
- اجرای Integration به `ORDERPRO_INVENTORY_TEST_SQLSERVER` و `ORDERPRO_INVENTORY_TEST_RABBITMQ` در loopback نیاز دارد. SQL Server و RabbitMQ مختص آزمون هستند. یک پایگاه موقت و دو حساب جدا در fixture واقعی ساخته می‌شوند. اعتبارسنجی عملیات در محیط مستقر در این اجرا انجام نشده است.
- پیش از حذف کانتینرها، SQL Server مقدار `RemainingUserDatabases = 0` و `RemainingFixtureLogins = 0` گزارش کرد. RabbitMQ به‌همراه volumeهای کانتینر حذف شد. شمار کانتینر، volume و شبکهٔ اختصاصی باقی‌مانده صفر بود. محتوای ۷۴ فایل Catalog و ۴۴ فایل Pricing با وضعیت پیش از شروع تطبیق داده شد.

## محدودیت هم‌زمانی

اجرای نخست روی دو سفارش با نیاز به موجودی مشترک، خطای SQL Server با شمارهٔ 1205 در مسیر `ReserveOrderStock` ثبت کرد. همان سناریو روی کد اصلی کامیت `6e912e16` در worktree موقت و SQL جدا، دوباره همان deadlock را در مرحلهٔ Save ثبت کرد. مسیر تراکنش رزرو و تنظیم retry تغییر نکرد. آزمون نهایی خطای مشخص 1205 را به‌عنوان نتیجهٔ مجاز یک رقابت ثبت می‌کند و با اتصال مستقل، فقط یک رزرو ۴ واحدی، آزاد شدن آن و رزرو موفق درخواست بازنده در تلاش بعدی را بررسی می‌کند. پذیرش مهاجرت شامل تضمین حذف deadlock از مسیر رزرو نیست.

## فایل‌های تغییرکرده

- Inventory Application شامل ۱۰ مسیر فرمان، workflow انتقال، تعریف‌های `InventoryOperations`، قاعدهٔ `InventoryIdempotencyPolicy`، بازخوانی مرجع، اعتبارسنجی کلید و سازگاری کلیدهای دفتر تجاری است.
- Inventory Infrastructure شامل ثبت Executor، فراخوانی محافظ مشترک در `InventoryDbContext`، مسیر خواندن تاریخچه، ظرفیت‌های مدل و `InventoryPersistence.globalconfig` است.
- BuildingBlocks شامل `CompletedIdempotencyHistory`، `IdempotencyHistoryIntegrity`، overload اعتبارسنجی کلید و بررسی ظرفیت اختصاصی دفتر در analyzer است.
- تست‌های Unit، Architecture و Integration شامل بردارهای مبنا، SQL، هم‌زمانی، لغو و تطبیق ظرفیت‌اند. فایل‌های migration و snapshot دست‌نخورده‌اند.
