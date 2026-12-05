# ثبت یافته‌ها

## OP-ARCH-001

**عملیات تشخیصی رمزنگاری در انتشار API**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | High / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Identity |
| پروژه و لایه | OrderPro.Modules.Identity.Presentation |
| دسته | 06-api |
| فایل دقیق و خطوط | [TestEncryption.cs L9](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/TestEncryption.cs#L9>) · 9–21 · src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/TestEncryption.cs |
| شاهد و رفتار فعلی | IEndpoint بدون شرط محیطی ثبت می‌شود و عملیات برگشت‌پذیر و خروجی تشخیصی را با AllowAnonymous ارائه می‌کند. مسیر و مقادیر حساس در گزارش درج نشده‌اند. |
| مسئله معماری و مبنا | عملیات تشخیصی رمزنگاری در انتشار API؛ 06-api، مجوز پیش‌فرض و مسئولیت Presentation |
| اثر کسب‌وکار | عملیات تشخیصی عمومی خارج از گردش کار احراز هویت |
| اثر فنی | سطح در معرض دسترس سرویس رمزنگاری افزایش می‌یابد. دسترسی عملی در محیط عملیاتی بررسی نشده است. |
| علت | کد تشخیصی در اسکن عمومی IEndpoint قرار دارد |
| اصلاح پیشنهادی | حذف آن از کاتالوگ endpointهای منتشرشده |
| راه جایگزین | انتقال به تست داخلی جدا از host |
| تلاش و ریسک | کم؛ کم، مصرف‌کننده داخلی احتمالی بررسی شود |
| وابستگی | — |
| معیار پذیرش | فهرست endpointهای host در پیکربندی انتشار فاقد عملیات تشخیصی باشد. |

## OP-ARCH-002

**علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | High / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Finance؛ Identity، Pricing، Inventory، Finance Outbox و نمونه‌های Inbox در Customers، Finance، Inventory، Catalog، Notification و Ordering. هر مسیر با ثبت DI خودش ارزیابی شود. |
| پروژه و لایه | OrderPro.Modules.Finance.Infrastructure |
| دسته | 08-integration-events و ADR 0001 |
| فایل دقیق و خطوط | [ProcessOutboxJob.cs L50](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs#L50>) · 50–73، 88، 105–120 · src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs |
| شاهد و رفتار فعلی | catch خطا را ثبت می‌کند و Update پیام ProcessedOnUtc را مقداردهی می‌کند. query فقط ProcessedOnUtc IS NULL را برمی‌گرداند. |
| مسئله معماری و مبنا | علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده؛ 08-integration-events و ADR 0001، تحویل قابل بازیابی |
| اثر کسب‌وکار | شکست موقت می‌تواند واکنش مورد انتظار ماژول مقصد را متوقف کند |
| اثر فنی | پیام در تکرار عادی job بازیابی نمی‌شود |
| علت | مدل وضعیت خطا و موفقیت در مسیرهای قدیمی یکسان است |
| اصلاح پیشنهادی | تعریف retry محدود، زمان تلاش بعدی و وضعیت قرنطینه قابل replay |
| راه جایگزین | الگوی retry موجود در Ordering Outbox را پس از تطبیق semantics استفاده کنید |
| تلاش و ریسک | زیاد؛ زیاد، replay تاریخی ممکن است اثر تکراری داشته باشد |
| وابستگی | OP-ARCH-005 |
| معیار پذیرش | شکست گذرا دوباره پردازش شود و شکست پایدار با دلیل در وضعیت قابل مشاهده قرار گیرد. |

## OP-ARCH-003

**خواندن جداول مالک ماژول دیگر در FieldSales**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | High / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | FieldSales؛ [GetSalesLineProductsQueryHandler.cs L29](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/SalesLineProducts/Queries/GetSalesLineProductsQueryHandler.cs#L29>) |
| پروژه و لایه | OrderPro.Modules.FieldSales.Application |
| دسته | 02-modules |
| فایل دقیق و خطوط | [GetVisitActivitiesQueryHandler.cs L44](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/Visits/Queries/GetVisitActivities/GetVisitActivitiesQueryHandler.cs#L44>) · 44–60 · src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/Visits/Queries/GetVisitActivities/GetVisitActivitiesQueryHandler.cs |
| شاهد و رفتار فعلی | FROM [ordering].Orders و FROM [pricing].VendorProducts در handler دیگر همین ماژول. |
| مسئله معماری و مبنا | خواندن جداول مالک ماژول دیگر در FieldSales؛ 02-modules، 07-database و ADR 0001 |
| اثر کسب‌وکار | فعالیت ویزیت و نمایش محصولات به تغییرات جداول خارجی حساس‌اند |
| اثر فنی | قرارداد خواندن و مجوز DB از schema مالک عبور می‌کند |
| علت | ترکیب داده در SQL مصرف‌کننده |
| اصلاح پیشنهادی | واکشی دسته‌ای با قرارداد مالک یا projection محلی با مالکیت و تازگی تعریف‌شده |
| راه جایگزین | استثنای read-only مصوب با قرارداد schema و تست سازگاری |
| تلاش و ریسک | متوسط؛ متوسط، ترتیب، تازگی و فیلترها باید ثابت بمانند |
| وابستگی | OP-ARCH-004 |
| معیار پذیرش | تست قرارداد خروجی و کنترل SQL مرز schema هر دو مسیر را پوشش دهد. |

## OP-ARCH-004

**اختلاف قواعد معماری با قراردادهای PublicApi**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Catalog؛ همه مصرف‌کنندگان PublicApi در ماتریس ثبت شده‌اند. |
| پروژه و لایه | OrderPro.Modules.Catalog.Application |
| دسته | 00-core و 02-modules |
| فایل دقیق و خطوط | [OrderPro.Modules.Catalog.Application.csproj L5](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/OrderPro.Modules.Catalog.Application.csproj#L5>) · 5–9 · src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/OrderPro.Modules.Catalog.Application.csproj |
| شاهد و رفتار فعلی | ProjectReferenceهای PublicApi مجزا، پیاده‌سازی در Infrastructure مالک و پذیرش PublicApi در ModuleTests قابل مشاهده‌اند. |
| مسئله معماری و مبنا | اختلاف قواعد معماری با قراردادهای PublicApi؛ 00-core و 02-modules، فهرست کانال‌ها فقط HTTP و Integration Events را تعریف کرده است |
| اثر کسب‌وکار | معیار بازبینی تغییرات بین ماژول‌ها برای تیم نامنسجم است |
| اثر فنی | خطر تکثیر قراردادهای بدون قاعده برای عملیات و authorization |
| علت | تکامل پیاده‌سازی و تست معماری بدون به‌روزرسانی قواعد |
| اصلاح پیشنهادی | تصویب ADR برای قراردادهای درون‌پردازه‌ای با مالک، سطح دسترسی و سیاست تراکنش |
| راه جایگزین | انتقال فقط وابستگی‌های فاقد توجیه به API مالک |
| تلاش و ریسک | متوسط؛ متوسط، رفتار و latency قراردادهای پرترافیک |
| وابستگی | — |
| معیار پذیرش | ADR، قواعد و آزمون معماری بر سر مجاز بودن هر نوع قرارداد هم‌نظر شوند. |

## OP-ARCH-005

**فاصله تراکنشی میان اثر handler و ثبت رسید**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | High / Suspected |
| اطمینان | متوسط درباره اثر عملیاتی |
| ماژول و ماژول‌های متأثر | Inventory |
| پروژه و لایه | OrderPro.Modules.Inventory.Infrastructure |
| دسته | 08-integration-events |
| فایل دقیق و خطوط | [IdempotentDomainEventHandler.cs L16](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Outbox/IdempotentDomainEventHandler.cs#L16>) · 16–30 · src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Outbox/IdempotentDomainEventHandler.cs |
| شاهد و رفتار فعلی | فراخوانی decorated.Handle پیش از درج رسید انجام می‌شود. از کد این decorator اتمیک بودن این دو اثر اثبات نمی‌شود. |
| مسئله معماری و مبنا | فاصله تراکنشی میان اثر handler و ثبت رسید؛ 08-integration-events، پردازش at-least-once |
| اثر کسب‌وکار | در صورت اثر غیر idempotent امکان اجرای دوباره وجود دارد |
| اثر فنی | race و crash window به نوع اثر و قید DB وابسته است |
| علت | رسید بعد از اثر در مسیر مستقل ثبت می‌شود |
| اصلاح پیشنهادی | برای اثر محلی از transaction مشترک و برای اثر broker از شناسه ثابت و dedup مقصد استفاده شود |
| راه جایگزین | idempotency در خود عملیات دامنه با کلید پایدار |
| تلاش و ریسک | زیاد؛ زیاد، اصلاح باید با retry هماهنگ شود |
| وابستگی | — |
| معیار پذیرش | تست قطع پردازش قبل و بعد از رسید و تحویل تکراری، اثر کسب‌وکار تکراری نداشته باشد. |

## OP-ARCH-006

**SQL مربوط به Identity در decorator ماژول Customers**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Customers؛ [CustomersModule.cs L150](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/CustomersModule.cs#L150>) |
| پروژه و لایه | OrderPro.Modules.Customers.Infrastructure |
| دسته | 02-modules و 08-integration-events |
| فایل دقیق و خطوط | [IdempotentDomainEventHandler.cs L16](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Outbox/IdempotentDomainEventHandler.cs#L16>) · 16–29، 41، 60 · src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Outbox/IdempotentDomainEventHandler.cs |
| شاهد و رفتار فعلی | SELECT و INSERT روی identity.OutboxMessageConsumers. در composition بررسی‌شده ثبت decorator فقط برای Integration Event handler دیده شد. |
| مسئله معماری و مبنا | SQL مربوط به Identity در decorator ماژول Customers؛ 02-modules و 08-integration-events، مالکیت schema |
| اثر کسب‌وکار | اثر عملی فعلی اثبات نشده و فعال‌سازی کد می‌تواند رسید را در مالک اشتباه بنویسد |
| اثر فنی | وابستگی persistence در کد موجود حتی با مسیر اجرایی احرازنشده |
| علت | پیاده‌سازی schema-qualified با schema غیرمالک |
| اصلاح پیشنهادی | تعیین وضعیت کد Outbox Customers و حذف مسیر متروک یا اصلاح schema پیش از استفاده |
| راه جایگزین | تست wiring برای مسیرهایی که باید فعال بمانند |
| تلاش و ریسک | کم؛ کم تا متوسط بسته به استفاده بیرونی |
| وابستگی | OP-ARCH-002 |
| معیار پذیرش | هیچ SQL برون‌ماژولی از decorator Customers عبور نکند. |

## OP-ARCH-007

**پوشش ناقص و فیلتر در سطح type در آزمون مرز ماژول**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | سراسری |
| پروژه و لایه | OrderPro.ArchitectureTests |
| دسته | 09-testing و ADR 0001 |
| فایل دقیق و خطوط | [ModuleTests.cs L39](<../../../tests/OrderPro.ArchitectureTests/Layers/ModuleTests.cs#L39>) · 39–آخر فایل · tests/OrderPro.ArchitectureTests/Layers/ModuleTests.cs |
| شاهد و رفتار فعلی | DataImport در آزمون سراسری حاضر نیست. فیلتر DoNotHaveDependencyOnAny ابتدا typeهای دارای قرارداد مجاز را کنار می‌گذارد و assertion مرز روی بقیه اعمال می‌شود. |
| مسئله معماری و مبنا | پوشش ناقص و فیلتر در سطح type در آزمون مرز ماژول؛ 09-testing و ADR 0001، enforce کردن مرزها |
| اثر کسب‌وکار | وابستگی غیرمجاز ممکن است از بازبینی خودکار عبور کند |
| اثر فنی | هم‌زمانی یک dependency مجاز و غیرمجاز در همان type از قلم می‌افتد |
| علت | فهرست دستی module و allowlist روی کل type |
| اصلاح پیشنهادی | استخراج فهرست از project graph و ارزیابی هر edge |
| راه جایگزین | تست fixture با یک dependency مجاز و یک dependency ممنوع در یک type |
| تلاش و ریسک | متوسط؛ کم |
| وابستگی | OP-ARCH-004 |
| معیار پذیرش | fixture ناسازگار fail شود و DataImport در مرز سراسری لحاظ شود. |

## OP-ARCH-008

**چند مرحله سازگاری در یک handler طولانی Checkout**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Ordering |
| پروژه و لایه | OrderPro.Modules.Ordering.Application |
| دسته | 04-application |
| فایل دقیق و خطوط | [CheckoutCartCommandHandler.cs L57](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Commands/CheckoutCart/CheckoutCartCommandHandler.cs#L57>) · 57–155، 214–329 · src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Commands/CheckoutCart/CheckoutCartCommandHandler.cs |
| شاهد و رفتار فعلی | Idempotency، بررسی مالکیت و branch، reservation، local serializable transaction، release و commit بیرونی در یک handler قرار دارند. |
| مسئله معماری و مبنا | چند مرحله سازگاری در یک handler طولانی Checkout؛ 04-application، تمرکز handler بر orchestration قابل آزمون |
| اثر کسب‌وکار | تغییر مرحله پرداخت یا تخفیف نیازمند حفظ رفتار شاخه‌های بازیابی است |
| اثر فنی | استدلال درباره مرز commit و retry دشوارتر می‌شود. سازوکار reconciliation موجود است. |
| علت | مراحل آماده‌سازی، commit و compensation در یک use case انباشته شده‌اند |
| اصلاح پیشنهادی | حفظ Checkout به‌عنوان مالک flow و جداسازی مراحل با نتایج مشخص با استفاده از CheckoutWorkflow موجود |
| راه جایگزین | ثبت transitionها با جدول تصمیم و پوشش تست پیش از تغییر ساختار |
| تلاش و ریسک | متوسط؛ زیاد، سازگاری replay و تخفیف |
| وابستگی | — |
| معیار پذیرش | آزمون replay، شکست رزرو، شکست commit و بازیابی در مرزهای قبلی عبور کند. |

## OP-ARCH-009

**نوع OrderSagaDbContext بدون مدل یا DbContext**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Low / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Ordering |
| پروژه و لایه | OrderPro.Modules.Ordering.Infrastructure |
| دسته | 01-architecture |
| فایل دقیق و خطوط | [OrderSagaDbContext.cs L1](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Database/OrderSagaDbContext.cs#L1>) · 1–5 · src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Database/OrderSagaDbContext.cs |
| شاهد و رفتار فعلی | تعریف کلاس تهی است و جست‌وجوی شناسه فقط همان تعریف را برگرداند. |
| مسئله معماری و مبنا | نوع OrderSagaDbContext بدون مدل یا DbContext؛ 01-architecture، DbContext و مالکیت روشن |
| اثر کسب‌وکار | هزینه فهم وضعیت طراحی سفارش |
| اثر فنی | نام کلاس به اشتباه به عنوان DbContext دوم در discovery شمرده می‌شود |
| علت | باقی‌مانده اسکلت کد |
| اصلاح پیشنهادی | حذف پس از بررسی هر مصرف‌کننده خارج solution |
| راه جایگزین | اگر توسعه مصوب دارد، تصمیم را در backlog نگه دارید |
| تلاش و ریسک | کم؛ کم |
| وابستگی | — |
| معیار پذیرش | جست‌وجوی مرجع و build تأیید کند که کد قابل حذف است. |

## OP-ARCH-010

**شکست قرارداد SQL فهرست عمومی برند**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Catalog |
| پروژه و لایه | OrderPro.Modules.Catalog.UnitTests |
| دسته | 09-testing |
| فایل دقیق و خطوط | [GetBrandsOrderingContractTests.cs L7](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/Brands/GetBrandsOrderingContractTests.cs#L7>) · 7–19 · src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/Brands/GetBrandsOrderingContractTests.cs |
| شاهد و رفتار فعلی | تست در خط ۱۰ ترتیب Name و سپس Id را انتظار دارد. SQL فعلی در خط ۵۶ ابتدا IsFavourite، سپس Priority و Name را مرتب می‌کند و فیلتر IsActive در خط ۲۹ حاضر است. Assert.Contains برای ترتیب شکست خورد. |
| مسئله معماری و مبنا | شکست قرارداد SQL فهرست عمومی برند؛ 09-testing، قراردادهای فعال |
| اثر کسب‌وکار | انتشار با suite ناموفق؛ اثر بر ترتیب یا فیلتر کاربران باید جداگانه احراز شود |
| اثر فنی | قرارداد متنی تست و SQL مورد انتظار همگام نیستند |
| علت | عدم تطابق assertion و متن بررسی‌شده؛ دلیل نهایی رفتار نیازمند تحلیل قرارداد است |
| اصلاح پیشنهادی | مقایسه تست و SQL با تصمیم Product و افزودن assertion رفتاری |
| راه جایگزین | حفظ smoke test متنی در کنار آزمون نتیجه |
| تلاش و ریسک | کم؛ متوسط، ترتیب خروجی API ممکن است قرارداد کلاینت باشد |
| وابستگی | — |
| معیار پذیرش | تست ترتیب و active-only رفتار مصوب را پوشش دهد و suite سبز شود. |

## OP-ARCH-011

**پوشش محدود migration در host**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | سراسری؛ [docs/field-sales-migration-upgrade.md](<../../../docs/field-sales-migration-upgrade.md>) |
| پروژه و لایه | OrderPro.Api |
| دسته | 07-database و فرایند استقرار ثبت‌شده در runbook |
| فایل دقیق و خطوط | [MigrationExtensions.cs L11](<../../../src/API/OrderPro.Api/Extensions/MigrationExtensions.cs#L11>) · 11–26 · src/API/OrderPro.Api/Extensions/MigrationExtensions.cs |
| شاهد و رفتار فعلی | ApplyMigrations در Program تنها در Development/Local فراخوانی می‌شود و extension فقط Customers، Identity و Assistant را پوشش می‌دهد. Runbook نیاز به اجرای مستقل Stage/Production را ذکر می‌کند. |
| مسئله معماری و مبنا | پوشش محدود migration در host؛ 07-database و فرایند استقرار ثبت‌شده در runbook |
| اثر کسب‌وکار | اگر مرحله مستقل اجرا نشود، کارهای وابسته به schema جدید ممکن است شروع نشوند |
| اثر فنی | یکپارچگی نسخه schema و image وابسته به فرایند استقرار است؛ وضعیت محیط‌ها بررسی نشده |
| علت | مالکیت migration محلی و rollout بازبینی‌شده خارج از startup |
| اصلاح پیشنهادی | ثبت و گیت کردن مرحله مستقل migration در شواهد استقرار |
| راه جایگزین | preflight فقط‌خواندنی برای نسخه‌های مورد نیاز پیش از پذیرش ترافیک |
| تلاش و ریسک | متوسط؛ زیاد، migrationهای حذف جدول نیازمند بررسی داده‌اند |
| وابستگی | — |
| معیار پذیرش | pipeline شاهد اجرای migrationهای مصوب و تاریخچه مطابق نسخه را ارائه کند. |

## OP-ARCH-012

**ابهام در قاعده جهت وابستگی composition ماژول**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Low / Confirmed |
| اطمینان | بالا درباره رفتار مشاهده‌شده |
| ماژول و ماژول‌های متأثر | Customers؛ این ساختار در گزارش معماری قبلی هم ثبت شده و در کد جاری تأیید شد. [CustomersModule.cs L50](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/CustomersModule.cs#L50>) |
| پروژه و لایه | OrderPro.Modules.Customers.Infrastructure |
| دسته | 01-architecture جهت وابستگی لایه‌ها را به داخل تعریف می‌کند و 05-infrastructure ثبت Presentation در composition ماژول را مقرر کرده است. |
| فایل دقیق و خطوط | [OrderPro.Modules.Customers.Infrastructure.csproj L5](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj#L5>) · 5 · src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj |
| شاهد و رفتار فعلی | ۱۳ پروژه Infrastructure به Presentation خودشان مرجع دارند. CustomersModule در خط ۵۰ assembly لایه Presentation را ثبت می‌کند. |
| مسئله معماری و مبنا | ابهام در قاعده جهت وابستگی composition ماژول؛ 01-architecture جهت وابستگی لایه‌ها را به داخل تعریف می‌کند و 05-infrastructure ثبت Presentation در composition ماژول را مقرر کرده است. |
| اثر کسب‌وکار | گسترش الگوی composition بدون معیار مشترک برای بازبینی |
| اثر فنی | وابستگی compile-time بین adapterهای همان ماژول؛ مرز خارجی درگیر نیست |
| علت | composition root ماژول و adapter persistence در یک assembly قرار دارند |
| اصلاح پیشنهادی | تفکیک قواعد composition مجاز از dependencyهای business و enforce کردن آن در CI |
| راه جایگزین | انتقال composition به host فقط اگر coupling عملی فراتر از ثبت مشاهده شد |
| تلاش و ریسک | کم؛ کم در صورت مستندسازی |
| وابستگی | OP-ARCH-007 |
| معیار پذیرش | قواعد و تست‌ها ثبت endpoint را مجاز بدانند و فراخوانی business از adapterهای بیرونی را محدود کنند. |

## OP-ARCH-013

**بازیابی claim واردات پس از ثبت اثر در ماژول مقصد**

| مشخصه | نتیجه |
|---|---|
| شدت و وضعیت | Medium / Suspected |
| اطمینان | متوسط درباره اثر عملیاتی |
| ماژول و ماژول‌های متأثر | DataImport؛ [ImportRecordRepository.cs L46](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/ImportRecords/ImportRecordRepository.cs#L46>) |
| پروژه و لایه | OrderPro.Modules.DataImport.Infrastructure |
| دسته | 02-modules |
| فایل دقیق و خطوط | [ApplyImportJob.cs L51](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Apply/ApplyImportJob.cs#L51>) · 51–70، 87–146 · src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Apply/ApplyImportJob.cs |
| شاهد و رفتار فعلی | claim محلی پیش از ApplyManyAsync ذخیره می‌شود. نتیجه پس از اجرای applicator محلی ذخیره می‌شود. selector در صورت ظرفیت باقی‌مانده رکورد Processing را دوباره انتخاب می‌کند. |
| مسئله معماری و مبنا | بازیابی claim واردات پس از ثبت اثر در ماژول مقصد؛ 02-modules، تراکنش مستقل و idempotency لازم در handoff |
| اثر کسب‌وکار | اگر applicator تکرارپذیر نباشد، بازیابی می‌تواند اثر مقصد را دوباره اعمال کند |
| اثر فنی | تراکنش محلی claim و commit مقصد یک مرز مشترک ندارند. عدم idempotency همه applicatorها اثبات نشده است. |
| علت | استقلال commitها و تشخیص بازیابی بر اساس Processing |
| اصلاح پیشنهادی | مستند کردن کلید idempotency هر applicator و کنترل آن در مقصد |
| راه جایگزین | ارسال کار معوق با قرارداد مالک و receipt پایدار |
| تلاش و ریسک | متوسط؛ متوسط، replay ممکن است با داده قدیمی برخورد کند |
| وابستگی | OP-ARCH-005 |
| معیار پذیرش | تست قطع پردازش پس از commit مقصد و قبل از ثبت نتیجه، اثر را بدون تکرار مخرب بازیابی کند. |
