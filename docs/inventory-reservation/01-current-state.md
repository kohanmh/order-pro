<div dir="rtl" lang="fa">

# وضعیت فعلی موجودی، رزرو سفارش و همگام‌سازی شرکت پخش

این سند خروجی فاز صفر است. هیچ تغییری در سورس پیش از ثبت این وضعیت اعمال نشده است.

## ۰.۱ کنترل اولیه

| مورد | مقدار ثبت‌شده |
| --- | --- |
| ریشه Workspace | `sources` شامل `OrderPro.Service` و `Frontend`؛ خود ریشه Git نیست |
| Backend | `OrderPro.Service` |
| Frontend | `Frontend` |
| برنچ Backend | `develop` |
| آخرین Commit Backend | `073b23820f0639863617253d36d2a9343ac038ae` — Merged PR 6799: feat: extend admin product, customer, and volume-discount list queries |
| وضعیت Git Backend | `develop` هم‌تراز با `origin/develop`؛ working tree تمیز |
| تغییرات ثبت‌نشده Backend | هیچ |
| برنچ Frontend | `develop` |
| آخرین Commit Frontend | `9889f843fc72bbab0a667af9bc74136655927d3e` — feat(admin,engagement): add custom list view and localizations for volume discounts |
| وضعیت Git Frontend | `develop` هم‌تراز با `origin/develop`؛ working tree تمیز |
| تغییرات ثبت‌نشده Frontend | هیچ |
| نسخه .NET SDK | `10.0.404` در `%USERPROFILE%\.dotnet`؛ دستور `dotnet` در PATH پیش‌فرض نشست نبود |
| Target Framework | `net10.0` از `Directory.Build.props` |
| Entity Framework Core | `Microsoft.EntityFrameworkCore.SqlServer` نسخه `10.0.11` در `Directory.Packages.props` |
| SQL Server مورد پشتیبانی | SQL Server از طریق EF Core SqlServer 10 و `Microsoft.Data.SqlClient` 8.0.0؛ قواعد پروژه: یک SQL Server و Schema جدا برای هر Module |
| SQL Server محلی این محیط | سرویس ویندوزی SQL و LocalDB پیدا نشد. کانتینر Docker با تصویر `mcr.microsoft.com/mssql/server:2022-latest` با نام `OrderPro.EngagementSqlTest` وجود دارد و در زمان بررسی متوقف بود. پورت میزبان `14333`. متغیرهای `ORDERPRO_*_TEST_SQLSERVER` تنظیم نشده بودند |
| Build رسمی Backend | `dotnet restore OrderPro.slnx` سپس `dotnet build OrderPro.slnx --no-restore` سپس `dotnet test --solution OrderPro.slnx --no-restore --max-parallel-test-modules 3` |
| تست رسمی Frontend | `corepack pnpm install --frozen-lockfile` سپس `corepack pnpm test` و `corepack pnpm typecheck` و `corepack pnpm lint` |
| Runner تست Backend | Microsoft.Testing.Platform از `global.json`؛ xUnit v3 |

هیچ تغییر ثبت‌نشده‌ای حذف یا بازنویسی نشد. دستور مخرب Git اجرا نشد.

## ساختار پروژه‌ها

### Backend

Modular Monolith با پروژه‌های Module:

- Domain / Application / Infrastructure / Presentation / IntegrationEvents / PublicApi
- Inventory و Ordering هر دو PublicApi دارند
- Host: `src/API/OrderPro.Api`
- تست Solution: `tests/OrderPro.ArchitectureTests`

ماژول‌های مرتبط: Inventory، Ordering، Catalog، Customers، Pricing، Engagement، Finance، FieldSales، Assistant، SalesAi، DataImport، Notification، MarketingIntel.

### Frontend

pnpm workspaces + Turborepo:

- `apps/customer`، `apps/sales`، `apps/driver`، `apps/admin-web`
- بسته‌های مشترک از جمله `@orderpro/localization` و `@orderpro/api-client`

## دستورالعمل‌های AGENTS.md

### Backend

`OrderPro.Service/AGENTS.md` به `.cursor/agents/AGENTS.md` و قواعد `.cursor/rules/00-core.mdc` تا `11-application-slice-files.mdc` ارجاع می‌دهد.

نکات مؤثر بر این مأموریت:

- تراکنش پیش‌فرض هر Module محلی است
- ارتباط بین‌ماژولی پیش‌فرض HTTP یا Integration Event است
- Query با Dapper و Command با EF
- Architecture tests نباید ضعیف شوند
- دستورالعمل اجرایی این مأموریت صریحاً تراکنش مشترک SQL برای Checkout و رزرو را الزامی کرده است؛ این مورد در بخش مغایرت‌ها ثبت می‌شود

### Frontend

`Frontend/AGENTS.md` و `agent-rules/`:

- متن UI فقط از `packages/localization` با `t(...)`
- پاسخ‌ها RTL
- Commit روی `develop` ممنوع مگر درخواست صریح
- تغییر Admin فقط با اجازه صریح؛ این مأموریت تغییر Admin را صریحاً خواسته است

## ۰.۲ مسیرهای بررسی‌شده

### Ordering

| کلاس | مسیر | وضعیت فعلی |
| --- | --- | --- |
| CheckoutCartCommandHandler | `src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Commands/CheckoutCart/CheckoutCartCommandHandler.cs` | سفارش را در تراکنش Serializable ذخیره می‌کند و پاسخ `PendingReservation` می‌دهد. رزرو موجودی داخل این تراکنش نیست |
| CheckoutWorkflow | `.../Carts/CheckoutWorkflow.cs` | انتخاب اقلام، شعبه فعال، آماده‌سازی قیمت و کاتالوگ |
| CheckoutScope | `.../Carts/CheckoutScope.cs` | فیلتر فروشنده |
| CheckoutResponse | `.../CheckoutCart/CheckoutResponse.cs` | `Submitted` / `PendingReservation` / `PendingDiscountCommit` |
| CartPolicies | `src/Modules/Ordering/src/OrderPro.Modules.Ordering.Domain/Carts/CartPolicies.cs` | قواعد تعداد و گروه‌بندی سبد |
| AddProductsToCartCommandHandler | `.../AddProductsToCart/AddProductsToCartCommandHandler.cs` | خواندن موجودی با `LookupAvailableQuantitiesAsync`؛ رزرو ندارد |
| تغییر تعداد سبد | `.../UpsertCartItem/UpsertCartItemCommandHandler.cs` | خواندن موجودی؛ رزرو ندارد |
| حذف از سبد | `.../RemoveCartItem/RemoveCartItemCommandHandler.cs` | بدون رزرو |
| دریافت سبد | `.../GetCart/GetCartQueryHandler.cs` | خواندن سبد |
| پیش‌نمایش سفارش | `.../PreviewCheckout/PreviewCheckoutCommandHandler.cs` | خواندن موجودی جایزه؛ رزرو ندارد |
| GetCartDiscountSuggestionsQueryHandler | `.../GetCartDiscountSuggestions/GetCartDiscountSuggestionsQueryHandler.cs` | خواندن موجودی دسته‌ای |
| تکرار سفارش | `.../ReorderOrder/ReorderOrderCommandHandler.cs` | خواندن موجودی هنگام ساخت سبد |
| VolumeGiftStock | `.../CheckoutCart/VolumeGiftStock.cs` | `GetAvailableQuantitiesAsync` با مسیر رزرو |
| Order / OrderLine / VendorOrder | Domain مربوط | `OrderLine.Quantity` عدد صحیح؛ چند `VendorOrder` برای شعب |
| OrderStatus / VendorOrderStatus / OrderLifecycle | Domain مربوط | وضعیت عملیاتی سفارش؛ وضعیت انتقال خارجی جدا نیست |
| OrderSubmittedDomainEventHandler | `.../CheckoutCart/OrderSubmittedDomainEventHandler.cs` | Commit تخفیف و انتشار `OrderSubmittedIntegrationEvent` |
| CompleteOrderCommandHandler | `.../CompleteOrder/CompleteOrderCommandHandler.cs` | Pending به Approved؛ موجودی را تغییر نمی‌دهد |
| CancelOrderCommandHandler | `.../CancelOrder/CancelOrderCommandHandler.cs` | فقط سفارش Pending را Cancelled می‌کند؛ آزادسازی موجودی ندارد |
| TransitionOrderCommandHandler / TransitionVendorOrderCommandHandler | Application مربوط | تغییر وضعیت دامنه؛ آزادسازی موجودی ندارند |
| OrderingDbContext | `.../Database/OrderingDbContext.cs` | `WriteDatabase`؛ همه `SqlException`ها به خطای هم‌زمانی تبدیل می‌شوند |
| OrderingModule | `.../OrderingModule.cs` | اتصال `WriteDatabase`؛ Saga روی Redis |
| PlaceOrder.Saga | `.../Presentation/Sagas/PlaceOrder/PlaceOrder.Saga.cs` | پس از OrderSubmitted پیام `InventoryReservationRequested` می‌فرستد |

### Inventory

| کلاس | مسیر | وضعیت فعلی |
| --- | --- | --- |
| Stock | `.../Domain/Stock/Stock.cs` | `OnHandQuantity`، `ReservedQuantity`، `QuarantinedQuantity`؛ `AvailableQuantity = Max(0, OnHand - Reserved - Quarantined)` محاسبه‌ای است |
| StockReservation | `.../Domain/Stock/StockReservation.cs` | رزرو عمومی با `ExpiresAtUtc` |
| StockMovement | `.../Domain/Stock/StockMovement.cs` | دفتر کل؛ `BalanceAfter` برابر OnHand |
| StockConfiguration و هم‌خانواده | Infrastructure Configurations | دقت `decimal(12,2)`؛ ایندکس یکتای فعال Warehouse+Product وجود ندارد |
| Warehouse | `.../Domain/Warehouses/Warehouse.cs` | `VendorBranchId` اختیاری؛ فیلد `IsDistributorManaged` ندارد |
| InventoryDbContext | `.../Database/InventoryDbContext.cs` | Schema `inventory`؛ تراکنش Serializable جدا؛ `SqlException` عمومی گرفته نمی‌شود |
| InventoryModule | `.../InventoryModule.cs` | همان نام اتصال `WriteDatabase` |
| InventoryApi / IInventoryApi | PublicApi و Infrastructure | قرارداد فعلی خواندن موجودی |
| ReserveStockCommandHandler | رزرو عمومی با WarehouseId صریح |
| ReserveOrderStockCommandHandler | رزرو Saga با انقضای ۲۴ ساعت و fallback به اولین انبار فعال |
| ReleaseOrderStockCommandHandler | آزادسازی رزروهای فعال ردیف سفارش |
| ExpireReservationsMaintenanceCommandHandler | انقضای رزروهای `StockReservations` بر اساس زمان |
| ReservationTransition / OrderItemReservationWorkflow | Commit / Release / Reverse برای رزرو عمومی |
| Commit/Release OrderItem | فقط HTTP ادمین |
| ReverseOrderItemReservationsCommandHandler | در سورس با این نام وجود ندارد؛ معادل فعلی `ReverseCommittedOrderItemCommandHandler` است |
| StoreAvailabilityScope | شعب را از Customers/Catalog می‌گیرد؛ همه انبارهای فعال شعبه را با `ORDER BY Code, Id` برمی‌گرداند |
| SellableStockSql | فرمول ردیفی `MAX(0, OnHand - Reserved - Quarantined)` موجود است |
| GetStoreProductAvailabilityQueryHandler | جمع موجودی قابل فروش همه انبارهای شعبه |
| GetStoreProductsAvailabilityQueryHandler | جمع چند انبار؛ اگر `ForReservation=true` فقط اولین انبار |
| StockLedger / Transfer / Receipt / CycleCount / RouteReturn | تغییر مستقیم OnHand |

Migrationهای Inventory:

- `20261121044736_Create Database`
- `20261129053359_AddRetryAndDeadLetterFieldsToOutboxInbox`
- فایل `InventoryDbContextModelSnapshot` در درخت فعلی وجود ندارد

## اتصال پایگاه داده

`OrderingModule` و `InventoryModule` هر دو `configuration.GetConnectionString("WriteDatabase")` را می‌خوانند. مقدار Connection String در این سند چاپ نشده است.

نتیجه بررسی بدون چاپ راز: دو Module در Host واحد از یک نام اتصال نوشتن استفاده می‌کنند. این شرط دستورالعمل برای تراکنش مشترک SQL برقرار است. اگر در استقرار واقعی دو دیتابیس جدا پشت این نام باشند، تراکنش مشترک باید متوقف شود.

## فرمول فعلی موجودی قابل فروش

در Domain و `SellableStockSql.RowAvailableS`:

`AvailableQuantity = MAX(0, OnHandQuantity - ReservedQuantity - QuarantinedQuantity)`

فیلد ذخیره‌شده `AvailableQuantity` وجود ندارد. فیلد `DistributorReservedQuantity` وجود ندارد.

## مسیرهای خواندن موجودی

| مسیر | قرارداد فعلی | رفتار فعلی | تغییر موردنیاز |
| --- | --- | --- | --- |
| Homepage / Catalog / Product Detail / Products By Ids / مشابه / طرح / شگفت‌انگیز | `IInventoryApi.GetPositiveStockMapResultAsync` از Catalog `StorefrontStock` | جمع انبارهای فعال شعبه | اتصال به منبع مشترک انبار قطعی پخش |
| افزودن تکی به سبد | `GetAvailableQuantityAsync` | جمع انبارهای شعبه | همان منبع مشترک |
| افزودن گروهی / تکرار سفارش / پیشنهاد تخفیف سبد | `LookupAvailableQuantitiesAsync` | دسته‌ای؛ شکست به ناموجود تبدیل نشود در Result path | همان منبع مشترک |
| تغییر تعداد سبد | `GetAvailableQuantityAsync` | همان | همان منبع مشترک |
| Preview / جایزه حجمی | `GetAvailableQuantitiesAsync` با `ForReservation=true` | فقط اولین انبار مرتب‌شده با Code | حذف تفاوت ForReservation برای انبار پخش؛ انبار قطعی `IsDistributorManaged` |
| Checkout | خواندن جایزه داخل Persist؛ رزرو بعد از Commit از طریق Saga | رزرو داخل تراکنش سفارش نیست | رزرو اتمیک در همان تراکنش |
| دستیار | HTTP `v1/inventory/assistant/...` | نباید عدد دقیق شعبه را به مشتری بدهد | حفظ عدم افشا؛ همان محاسبه |
| SalesAi | `LookupAvailableQuantitiesAsync` | همان lookup | همان منبع مشترک |
| ادمین موجودی | Queryهای GetStocks | نمایش OnHand / Reserved / Quarantined / Available | ستون‌های تفکیک رزرو پخش |

مصرف‌کنندگان `IInventoryApi` در Ordering: سبد، Preview، Checkout gifts، پیشنهاد تخفیف، Reorder.

Catalog از `GetPositiveStockMapResultAsync` و هشدار موجودی از `GetAvailableQuantityAsync` استفاده می‌کند.

Customers، Pricing، Engagement، Finance، FieldSales، DataImport و Notification مصرف مستقیم موجودی پیدا نشد. Assistant از HTTP Inventory استفاده می‌کند. MarketingIntel از HTTP intelligence/availability استفاده می‌ کند. مسیر Driver مرجوعی مسیر در Inventory `ApplyRouteReturnCommandHandler` است.

## مسیرهای نوشتن موجودی

| مسیر | رفتار فعلی | تغییر موردنیاز |
| --- | --- | --- |
| ReserveOrderStock پس از Saga | رزرو ۲۴ ساعته در `StockReservations`؛ انتخاب انبار با `GetActiveByVendorBranchAsync` و fallback `GetFirstActiveAsync` | برای سفارش جدید پخش اجرا نشود؛ Guard در برابر رزرو پخش |
| ReserveStock عمومی | رزرو مستقل با انقضا | حفظ برای عملیات مستقل |
| ReleaseOrderStock | آزادسازی رزرو Legacy | Guard اگر رزرو پخش وجود دارد |
| ExpireReservationsMaintenance | آزادسازی بر اساس زمان | فقط Legacy و رزرو مستقل |
| Commit / Release / Reverse ادمین | تغییر Reserved و در Commit کاهش OnHand | برای رزرو پخش مسدود شود |
| Complete / Approve / Ship / Deliver | در Ordering وضعیت را عوض می‌کنند؛ Commit موجودی خودکار در Complete دیده نشد | جلوگیری از کسر دوباره OnHand در تمام مسیرهای پس از سفارش برای DistributorAtomic |
| ApplyRouteReturn | افزایش OnHand پس از رزرو committed | برای انبار پخش موجودی قابل فروش را خودکار زیاد نکند |
| CreateReturnReceipt در Ordering | سند مرجوعی سفارش را ثبت می‌کند | Guard افزایش خودکار موجودی پخش در مسیر Inventory متناظر |
| Adjust / Receipt / CycleCount / Transfer / Import | تغییر مستقیم OnHand | برای `IsDistributorManaged=true` مسدود شود مگر قرنطینه محلی مجاز |

## رزرو فعلی سفارش

1. Checkout سفارش را Commit می‌کند و `PendingReservation` برمی‌گرداند.
2. Outbox رویداد `OrderSubmitted` را منتشر می‌کند.
3. Saga پیام `InventoryReservationRequestedIntegrationEvent` را می‌فرستد.
4. Inventory فرمان `ReserveOrderStock` را اجرا می‌کند.
5. در موفقیت، Saga به صدور فاکتور می‌رود.
6. در شکست رزرو، Saga لغو سفارش را درخواست می‌کند.
7. در شکست قطعی فاکتور، Saga `InventoryReleaseRequested` می‌فرستد.

اثر: بین Commit سفارش و رزرو، پنجره فروش بیش از موجودی وجود دارد. گزارش QA قبلی Deadlock شماره 1205 را در رقابت آخرین واحد ثبت کرده است.

## تعیین انبار فعلی

`ReserveOrderStockCommandHandler.ResolveStockAsync`:

- اگر `VendorBranchId` باشد: اولین انبار فعال شعبه با `OrderBy Code, ThenBy Id`
- در غیر این صورت یا اگر پیدا نشود: `GetFirstActiveAsync` یعنی اولین انبار فعال کل سیستم بر اساس Code

این fallback با دستورالعمل ممنوع است.

خواندن فروشگاهی همه انبارهای شعبه را جمع می‌زند. مسیر `ForReservation=true` فقط اولین انبار را برمی‌دارد. این دو عدد می‌توانند متفاوت باشند.

## هم‌زمانی فعلی

- رزرو سفارش در تراکنش Serializable جدا از Ordering اجرا می‌شود
- `OrderingDbContext.ExecuteAsync` هر `SqlException` را به `concurrencyError` تبدیل می‌کند و 1205 / 2601 / 2627 / Timeout را تفکیک نمی‌کند
- Retry محدود کل Persist برای Deadlock در Checkout وجود ندارد
- Application Lock شعبه‌ای وجود ندارد

## انقضا و سفارش نامشخص

رزرو Place-order با `now.AddHours(24)` ساخته می‌شود. Maintenance پس از انقضا موجودی را آزاد می‌کند. گذشت زمان امروز می‌تواند رزرو سفارش تعیین‌وضعیت‌نشده را آزاد کند.

وضعیت انتقال خارجی (`ReadyToSend`، `OutcomeUnknown` و غیره) وجود ندارد. `OrderStatus` و `VendorOrderStatus` برای این منظور استفاده می‌شوند در حالی که دستورالعمل آنها را برای وضعیت انتقال خارجی کافی نمی‌داند.

## Saga فعلی

`OrderSubmitted` → `InventoryReservationRequested` → `InventoryReserved` → `InvoiceIssuanceRequested` → `InvoiceIssued` → `OrderCompletionRequested`

فیلد `InventoryReservationMode` روی Order و رویداد وجود ندارد.

## لغو فعلی

`CancelOrderCommandHandler` موجودی را آزاد نمی‌کند. آزادسازی موجودی فقط از مسیر Saga شکست فاکتور و فرمان `ReleaseOrderStock` است. محدودیت وضعیت ارسال به شرکت پخش وجود ندارد.

## Frontend فعلی

- Customer عدد موجودی شعبه را در کارت نشان نمی‌دهد؛ وضعیت موجود/ناموجود و سقف افزایش تعداد از Backend می‌آید
- جمع انبار در فرانت انجام نمی‌شود
- پیام موفقیت فعلی: «سفارش شما با موفقیت ثبت شد»
- پیام تخفیف در انتظار با متن دستورالعمل یکی نیست
- کلید Idempotency در چرخه Checkout حفظ می‌شود
- Admin ستون‌های OnHand / Reserved / Quarantined / Available را نشان می‌دهد؛ تفکیک رزرو پخش ندارد
- Admin عملیات Commit / Release / Reverse روی رزرو دارد

## مغایرت‌های قطعی سورس با دستورالعمل

| فایل / کلاس | دلیل | اثر |
| --- | --- | --- |
| `ReserveOrderStockCommandHandler` | `warehouse ??= GetFirstActiveAsync` و انتخاب اولین انبار شعبه با Code | رزرو ممکن است از انبار شعبه دیگر یا اولین انبار سیستم انجام شود |
| `PlaceOrder.Saga` و `CheckoutCartCommandHandler` | رزرو پس از Commit سفارش و از RabbitMQ | سفارش بدون رزرو معتبر ثبت می‌شود؛ پنجره Oversell |
| `GetStoreProductsAvailabilityQueryHandler` | جمع چند انبار در خواندن عادی و Take(1) در ForReservation | عدد قابل فروش مسیرها یکسان نیست |
| `StoreAvailabilityScope.LoadWarehouseIdsAsync` | همه انبارهای فعال شعبه | انبار غیرقطعی در جمع موجودی وارد می‌شود |
| `ExpireReservationsMaintenanceCommandHandler` و انقضای ۲۴ ساعت | آزادسازی با گذشت زمان | رزرو سفارش تعیین‌وضعیت‌نشده ممکن است آزاد شود |
| `CancelOrderCommandHandler` | آزادسازی موجودی ندارد | پس از رزرو Legacy، لغو مستقیم موجودی را برنمی‌گرداند مگر مسیر Saga |
| `OrderingDbContext` | همه SqlException به concurrency | Deadlock 1205 از Timeout و خطای قید جدا نمی‌شود؛ Retry کل Persist نیست |
| قواعد `.cursor/rules/01-architecture.mdc` و `02-modules.mdc` | تراکنش فقط داخل یک Module | دستورالعمل اجرایی تراکنش مشترک Ordering+Inventory روی `WriteDatabase` را الزامی کرده است. پیاده‌سازی طبق دستورالعمل انجام می‌شود و این مغایرت قاعده داخلی ثبت می‌گردد |
| `InventoryDbContextModelSnapshot` | فایل Snapshot در سورس نیست | Migration جدید باید Snapshot را ایجاد/به‌روز کند |
| `ReverseOrderItemReservationsCommandHandler` | نام کلاس در سورس نیست | معادل `ReverseCommittedOrderItemCommandHandler` بررسی و Guard می‌شود |
| `CreateReturnReceiptCommandHandler` | در Ordering است و موجودی Inventory را مستقیم زیاد نمی‌کند | Guard افزایش موجودی پخش باید روی مسیر Inventory مرجوعی اعمال شود |

معماری جایگزین انتخاب نشد. فازهای بعد طبق همین دستورالعمل ادامه می‌یابند.

## تغییر موردنیاز جمع‌بندی مسیرها

خواندن: همه مسیرهای خرید باید انبار فعال `IsDistributorManaged` همان شعبه را بخوانند و فرمول `SellableStockSql.RowAvailableS` را یک‌بار روی `ReservedQuantity` اعمال کنند.

نوشتن رزرو جدید: فقط Stored Procedure داخل تراکنش Checkout.

همگام‌سازی: فقط Snapshot کامل شرکت پخش با حفظ رزروهای تعیین‌وضعیت‌نشده.

آزادسازی: فقط لغو پیش از ارسال، رد قطعی، یا Reconcile با اثبات اثر در Snapshot.

</div>
