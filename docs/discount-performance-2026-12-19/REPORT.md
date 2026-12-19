<div dir="rtl" lang="fa">

# گزارش بهینه‌سازی موتور تخفیف، سبد و وضعیت طرح‌ها

تاریخ: ۱۹ دسامبر ۲۰۲۶  
محدوده: Backend و SQL در `OrderPro.Service`  
محدودیت اعمال‌شده: هیچ ایندکسی روی `[engagement].[DiscountCustomers]` ایجاد نشده است.

شناسه‌های Stage فقط به‌عنوان نمونه بررسی قبلی ذکر شده‌اند و در کد Production استفاده نشده‌اند.

---

## گزارش اول — تغییرات سورس

### فایل‌های اصلی

| فایل | دلیل | رفتار قبلی | رفتار جدید |
|---|---|---|---|
| `DiscountCandidateSql.cs` | کوئری کند کاندیدا | چند `EXISTS/NOT EXISTS` وابسته و `OPENJSON` تکراری | پارس یک‌باره JSON و تطبیق گروهی جداول هدف |
| `DiscountSchemeLoader.cs` | بارگذاری طرح و مخاطب | `GROUP BY` روی کل `DiscountCustomers` و قفل سراسری | کاندیدای گروهی، تشخیص طرح محدود، عضویت مشتری، Cache نسخه‌دار |
| `DiscountAudienceCache.cs` | صف مشترک مشتریان | `SemaphoreSlim(1,1)` برای همه | Cache طرح‌های محدود سراسری + عضویت هر مشتری + قفل نواری |
| `DiscountSchemeLoadTelemetry.cs` | تشخیص گلوگاه | زمان مرحله‌ای ناکافی | شمارنده و زمان SQL کاندیدا، مخاطب، Cache، پله و هدف |
| `GetMobilePromotionStatusesQueryHandler.cs` | ۲۰ اجرای Handler تک‌طرح | حلقه `Send(GetMobilePromotionStatusQuery)` | یک بار سبد، یک بار ارزیابی گروهی |
| `GetMobilePromotionStatusQueryHandler.cs` | یکسان‌سازی مسیر تکی و گروهی | منطق جدا | استفاده از `PromotionStatusEvaluator` |
| `PromotionStatusEvaluator.cs` | پردازش گروهی واقعی | فراخوانی تکراری شعبه/دسته/محصول برای هر طرح | Context مشترک، Batch محصول، فیلتر فروشنده در حافظه |
| `AmazingProductCandidateLoader.cs` | اسکن مخاطب | خواندن کل جدول مخاطب | مخاطب فقط پس از شناسه‌های جاری |
| `CustomerApi.cs` | تکرار دسترسی فروشگاه/شعبه | هر فراخوانی دوباره Query | Cache در محدوده همان درخواست Scoped |
| `RequestCachedUserProductAccess.cs` | دسته کاربر تکراری | فراخوانی Identity برای هر Query داخلی | Cache موفق در همان درخواست Catalog |
| `PriceCartQueryHandler.cs` و `GetProductSchemesQueryHandler.cs` | پایش | لاگ کلی | زمان کاندیدا/مخاطب/Cache بدون شناسه شخصی |
| ایندکس‌های هدف‌گیری EF + Migration + اسکریپت‌ها | Seek روی جداول کوچک هدف | ایندکس تک‌ستونه `DiscountId` | ایندکس ترکیبی هدف‌گیری؛ بدون تغییر `DiscountCustomers` |

### اثر روی ماژول‌ها

- مرز Modular Monolith حفظ شده است. Engagement به جدول داخلی Catalog/Customers/Ordering دسترسی مستقیم ندارد.
- قرارداد APIهای پنج‌گانه تغییر نکرده است.
- قواعد مالک کالا، شعبه، مخاطب، موجودی، مالیات و تخصیص تخفیف حذف یا ساده‌سازی نشده‌اند.
- مسیر Product Schemes همچنان Snapshot تعدادی سبد را استفاده می‌کند و دریافت کامل سبد قیمت‌گذاری‌شده را برنگردانده است.

### قرارداد API

تغییری در مسیر، بدنه یا شکل پاسخ اعمال نشده است.

### ریسک باقی‌مانده

- چون ایندکس جدید روی `DiscountCustomers` ممنوع است، در Cache Miss هنوز ممکن است SQL Server روی Columnstore اسکن کند. اسکن `GROUP BY` کل جدول حذف شده، اما Seek مشتری تضمین نمی‌شود.
- Cache فرآیندی است. پس از تغییر مخاطب، Invalidation همان Replica را تازه می‌کند؛ Replicaهای دیگر تا پایان TTL حداکثر دو دقیقه‌ای ممکن است مقدار قبلی را ببینند.
- `Database.Migrate()` در Startup می‌تواند Migration ایندکس‌های هدف‌گیری را اجرا کند. روی Stage/Production باید با مجوز و پنجره نگهداری هماهنگ شود. ساخت ایندکس `DiscountCustomers` در این Migration وجود ندارد.
- اندازه‌گیری Stage و Query Store در این محیط ممکن نشد.

---

## گزارش دوم — مقایسه SQL

اعداد قبل از خود تسک و Query Store آمده است. اعداد بعد در این محیط اندازه‌گیری نشده‌اند.

| Query | زمان قبل | زمان بعد | Logical Reads قبل | Logical Reads بعد | CPU قبل | CPU بعد |
|---|---|---|---|---|---|---|
| انتخاب کاندیدای سبد ۳۳ محصولی | حدود ۲۲۰۹–۲۳۰۰ ms | اندازه‌گیری نشد | حدود ۲۸۵۱۴۲ | اندازه‌گیری نشد | حدود ۲۱۹۰ ms | اندازه‌گیری نشد |
| انتخاب کاندیدای یک محصول | حدود ۵۶۴–۵۸۳ ms | اندازه‌گیری نشد | گزارش نشده | اندازه‌گیری نشد | گزارش نشده | اندازه‌گیری نشد |
| مخاطب مشتری در Cache Miss | میانگین ۳۵۱۹ ms | اندازه‌گیری نشد | حدود ۱۶۶۱۹۸۱ | اندازه‌گیری نشد | گزارش نشده | اندازه‌گیری نشد |
| مخاطب در Cache Hit | قبلاً پشت قفل سراسری | باید حافظه‌ای باشد؛ اندازه‌گیری نشد | اسکن جدول | بدون SQL پس از گرم شدن Cache | — | — |

برابری خروجی کوئری قدیم و جدید:

- منطق گروهی با قاعده قبلی یکی است: نبود ردیف هدف = عمومی؛ وجود ردیف و Hit=1 = تطبیق؛ وجود ردیف و Hit=0 = حذف.
- ترتیب `Priority DESC, Id ASC` حفظ شده است.
- تست واحد ۱۰۰ ترکیب تصادفی کنترل‌شده برابری قاعده را تأیید کرد.
- تست Differential روی SQL Server نوشته شد، اما چون `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` تنظیم نبود Skip شد.

---

## گزارش سوم — مقایسه API

| API | زمان قبل Stage | زمان بعد | درصد بهبود | Query قبل | Query بعد |
|---|---|---|---|---|---|
| `PUT /v1/ordering/carts/{id}/items` | 2407 ms | اندازه‌گیری نشد | — | PriceCart غالب | همان مسیر، موتور مشترک سریع‌تر شده؛ عدد واقعی موجود نیست |
| `GET /v1/catalog/products` | 2759 ms | اندازه‌گیری نشد | — | Preview تخفیف غالب | مخاطب/کاندیدا بهینه شده؛ عدد واقعی موجود نیست |
| `GET /v1/engagement/promotions/product-schemes` | 2422 ms | اندازه‌گیری نشد | — | Load طرح | Snapshot تعدادی حفظ شد |
| `POST /v1/mobile/portal/promotions/{id}/status` | 2571 ms | اندازه‌گیری نشد | — | Handler تک‌طرح | همان Evaluator مشترک |
| `POST /v1/mobile/portal/promotions/statuses` | 6942 ms | اندازه‌گیری نشد | — | ۲۰ Handler تک‌طرح | یک ارزیابی گروهی |

اهداف p95 تسک تا اندازه‌گیری واقعی Stage/محیط مجاز تأیید نشده‌اند.

---

## گزارش چهارم — کاهش عملیات تکراری

شواهد Stage برای ۲۰ طرح:

| عملیات | تعداد قبل | تعداد بعد مورد انتظار | علت |
|---|---|---|---|
| دریافت سبد | ۱ | ۱ | قبلاً اصلاح شده و حفظ شد |
| محاسبه کامل تخفیف سبد | ۱ | حداکثر ۱ | Snapshot سبد یک بار به Evaluator داده می‌شود |
| دسترسی فروشگاه | ۲۵ | ۱ در محدوده درخواست | Cache درخواست `CustomerApi` |
| گروه مشتری | ۲۵ | ۱ | همان Cache درخواست |
| گروه فروشگاه | ۲۵ | ۱ | همان Cache درخواست |
| شعبه فروشگاه | ۲۰ | ۱ | Cache درخواست شعبه‌ها |
| دسته‌بندی کاربر | ۴۹ | ۱ در محدوده درخواست Catalog | `RequestCachedUserProductAccess` |
| Handler کامل تک‌طرح | ۲۰ | ۰ | `EvaluateManyAsync` |
| دریافت وضعیت ۲۰ طرح | ۲۰ اجرای کامل | ۱ ارزیابی گروهی + محاسبه حافظه‌ای هر طرح | حلقه MediatR حذف شد |

برای دسته‌های طرح، قرارداد فعلی Catalog فقط اتحاد شناسه محصول را برمی‌گرداند. به همین دلیل برای هر `CategoryId` یکتا هنوز یک فراخوانی لازم است؛ این تعداد دیگر با تعداد طرح‌ها خطیِ تکراری نیست.

خطای یک طرح نامعتبر کل پاسخ Batch را حذف نمی‌کند. ترتیب شناسه‌های درخواست حفظ می‌شود.

---

## گزارش پنجم — دیتابیس

### ایندکس‌های جدید پیشنهادی، فقط روی جداول هدف‌گیری

- `IX_DiscountProducts_DiscountId_ProductId`
- `IX_DiscountProducts_ProductId_DiscountId`
- `IX_DiscountVendors_DiscountId_VendorId`
- `IX_DiscountVendors_VendorId_DiscountId`
- `IX_DiscountCatalogCategories_DiscountId_CategoryId`
- `IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId`
- `IX_DiscountStoreCategories_DiscountId_StoreCategoryId`
- `IX_DiscountTiers_DiscountId_ThresholdFrom`

ترتیب `DiscountId` سپس ستون هدف برای بارگذاری مجموعه یک طرح و Group By کوئری جدید مناسب است. ترتیب معکوس کالا/فروشنده برای فیلتر ورودی‌های کوچک نگه داشته شد.

### بررسی شد و ایندکس جدید لازم نبود

- `DiscountCustomers`: طبق دستور صریح هیچ ایندکس جدیدی ساخته نشد. Columnstore موجود دست نخورده ماند.
- `DiscountTierGiftOptions(TierId)` و `DiscountTierGiftOptionItems(OptionId)` از Migration قبلی وجود دارند.

### استقرار

اسکریپت‌ها:

- `scripts/discount-performance/01-PreDeploymentChecks.sql`
- `scripts/discount-performance/02-DiscountPerformanceIndexes.sql`
- `scripts/discount-performance/03-PostDeploymentValidation.sql`
- `scripts/discount-performance/04-RollbackDiscountIndexes.sql`

Migration: `20261219110741_AddDiscountTargetingIndexes`  
`EngagementDbContextModelSnapshot` و Designer همین Migration با مدل فعلی هم‌تراز شده‌اند.  
اسکریپت‌ها Idempotent هستند و ایندکس تکراری نمی‌سازند.  
روی Stage/Production اجرا نشده است.  
Rollback فقط ایندکس‌های هدف‌گیری همین تغییر را حذف می‌کند.

حجم ایندکس و اثر Import بدون دسترسی به دیتابیس واقعی برآورد عددی نشد. جداول هدف نسبت به ۲۴۴ میلیون ردیف مخاطب کوچک‌ترند، اما عدد دقیق فضا گزارش نمی‌شود.

---

## گزارش ششم — تست‌ها

محیط Restore به‌خاطر قطع Nexus با `https://api.nuget.org/v3/index.json` انجام شد. `NuGetAudit` به‌خاطر همان قطع موقتاً خاموش شد.

| مجموعه | کل | موفق | ناموفق | Skip |
|---|---|---|---|---|
| Engagement UnitTests | 200 | 200 | 0 | 0 |
| Engagement ArchitectureTests | 27 | 27 | 0 | 0 |
| Engagement ContractTests | 8 | 8 | 0 | 0 |
| Engagement IntegrationTests | 11 | 3 | 0 | 8 |
| Catalog UnitTests | 124 | 124 | 0 | 0 |
| Catalog ArchitectureTests | 27 | 27 | 0 | 0 |
| Ordering UnitTests | 335 | 335 | 0 | 0 |
| Ordering ArchitectureTests | 27 | 27 | 0 | 0 |
| Customers UnitTests | 91 | 91 | 0 | 0 |
| Customers ArchitectureTests | 27 | 27 | 0 | 0 |
| Pricing UnitTests | 37 | 37 | 0 | 0 |
| Pricing ArchitectureTests | 27 | 27 | 0 | 0 |
| Inventory UnitTests | 55 | 55 | 0 | 0 |
| Assistant UnitTests | 192 | 192 | 0 | 0 |
| Frontend contract tests | 754 | 750 | 1 | 3 |

تست مقایسه‌ای SQL و تست مخاطب SQL به‌خاطر نبود سرور آزمایشی Skip شدند. این Skip معادل Pass حساب نشده است.

شکست Frontend مربوط به متن فارسی داخل `apps/admin-web/src/features/engagement/components/discount-name-percent-warning/discount-name-percent-warning.tsx` است و به این تغییر Backend مربوط نیست. فرانت در این تسک تغییر داده نشد.

تست‌های اجرا نشده:

- Differential SQL روی SQL Server آزمایشی
- Performance و Load
- تأیید Seq / Query Store
- Playwright
- IntegrationTests وابسته به SQL برای Catalog/Ordering/Customers
- Build کامل `OrderPro.slnx` در Release

---

## گزارش هفتم — چک‌لیست تکمیل

| مورد | وضعیت |
|---|---|
| بازنویسی `LoadScopedCandidateIdsAsync` با SQL گروهی Parameterized | Implemented |
| یک Command / یک Round Trip برای کاندیدا | Implemented |
| حفظ ترتیب و عدم تکرار DiscountId | Implemented / Unit Verified |
| برابری SQL قدیم و جدید روی SQL Server | Not Tested — سرور آزمایشی موجود نبود |
| عدم افزودن `DiscountCustomers` به Group By جداول کوچک | Implemented / Unit Verified |
| حذف `GROUP BY` کل جدول مخاطب | Implemented |
| حذف کامل اسکن ۲۴۴ میلیون ردیف در Cache Miss | Blocked — ایندکس جدول ممنوع شد؛ اسکن Columnstore در Miss ممکن است |
| Cache عضویت در سطح مشتری، نه زیرمجموعه کاندیدا | Implemented / Unit Verified |
| حذف Semaphore سراسری مشتریان | Implemented |
| Invalidation پس از ایجاد/ویرایش/بایگانی طرح | Implemented |
| هماهنگی Cache بین Replica | Not Applicable به‌صورت تضمینی — Cache فرآیندی است |
| ایندکس‌های هدف‌گیری + اسکریپت استقرار و Rollback | Implemented — روی DB مشترک اجرا نشد |
| ایندکس روی `DiscountCustomers` | Not Applicable — ممنوع شد |
| Batch واقعی وضعیت طرح‌ها بدون `Task.WhenAll` | Implemented / Unit Verified |
| سبد و مخاطب مشترک در Batch | Implemented |
| استفاده مجدد Context درخواست در Customers/Catalog | Implemented |
| Product Schemes بدون بازگشت به سبد سنگین | Implemented — مسیر قبلی حفظ شد |
| تغییر فرانت | Not Applicable — صفحه محصول `product-schemes` و لیست طرح Batch را از قبل صدا می‌زند |
| Logging مرحله‌ای بدون داده حساس | Implemented |
| تست کارتن/تخصیص موجود | Verified در UnitTests موجود |
| تست Performance قبل/بعد | Not Tested |
| اندازه‌گیری p95 API | Not Tested |
| عدم تغییر قواعد بیزینسی | Implemented — قواعد حذف نشدند؛ Regression کامل Stage اجرا نشد |
| گزارش فارسی | Implemented |

---

## برنامه استقرار و بازگشت

1. روی محیط مستقل، در صورت وجود، اسکریپت‌های 01 تا 03 را اجرا کنید.
2. Migration یا اسکریپت ایندکس هدف‌گیری را روی Stage/Production فقط با مجوز اجرا کنید.
3. هیچ اسکریپتی نباید ایندکس `DiscountCustomers` بسازد. اسکریپت 01 و 03 در صورت مشاهده ایندکس‌های ممنوع توقف می‌کنند.
4. برای بازگشت ایندکس‌های هدف‌گیری، `04-RollbackDiscountIndexes.sql` یا `Down` همان Migration کافی است.
5. بازگشت کد بدون Rollback ایندکس هم ممکن است؛ ایندکس‌های هدف‌گیری برای کوئری قدیم هم بی‌ضررند.

## جمع‌بندی پذیرش

بخش‌های کدی تسک پیاده‌سازی شده‌اند: کوئری گروهی کاندیدا، حذف `GROUP BY` کل مخاطب، Cache و قفل غیرسراسری، Batch وضعیت طرح، استفاده مجدد Context درخواست، ایندکس هدف‌گیری بدون دست زدن به `DiscountCustomers`، تست و اسکریپت استقرار.

معیارهای زمانی Stage و حذف کامل اسکن جدول ۲۴۴ میلیونی در Cache Miss تأیید نشده‌اند. گلوگاه باقی‌مانده محتمل، خواندن Columnstore جدول `DiscountCustomers` در Cache Miss است؛ رفع آن با ایندکس طبق دستور انجام نشد.

</div>
