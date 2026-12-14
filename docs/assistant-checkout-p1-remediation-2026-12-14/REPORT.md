# گزارش نهایی اصلاحات دستیار هوشمند — ۱۴ آذر ۱۴۰۴ / ۱۴ دسامبر ۲۰۲۶

<div dir="rtl" lang="fa">

## ۱. نسخه و Commit بررسی‌شده

| مخزن | شاخه | Commit مبنا (HEAD) | وضعیت کار |
|------|------|-------------------|-----------|
| OrderPro.Service | `fix/assistant-checkout-p1-remediation` | `44d4e24a2ab336b9fc48d80b55cd5e7843bb1083` | تغییرات اصلاحی روی این شاخه، هنوز commit نشده |
| Frontend | `fix/assistant-checkout-p1-remediation` | `fa8f773cf8037ad1dfd401b76b27207c82314c5e` | تغییرات اصلاحی روی این شاخه، هنوز commit نشده |

مسیرهای محلی اجرا: `C:\Users\Aboubasir.nahid\sources\OrderPro.Service` و `C:\Users\Aboubasir.nahid\sources\Frontend` (مسیرهای `D:\Projects\orderpro\...` در این محیط موجود نبودند).

## ۲. مشکلات تأییدشده قبل از تغییر

1. **Fingerprint پیش‌فاکتور دستیار** از JSON خام/ورودی فرانت ساخته می‌شد؛ پس از Preview، نسخه سبد بازگشتی Ordering با Fingerprint اولیه ناسازگار می‌شد و Confirm رد می‌شد.
2. **methodsOnly** ممکن بود توکن تأیید صادر کند یا مسیر تأیید به توکن ناقص وابسته شود.
3. **سبد چندشعبه‌ای** در UI دستیار مدیریت کامل `vendorBranchId` نداشت و Ordering می‌توانست `Carts.VendorBranchRequired` برگرداند.
4. **جایزه کالایی** در Checkout عادی وجود داشت ولی در جریان دستیار انتخاب نمی‌شد.
5. **پیشنهاد همسایگی** سابقه «سایر فروشگاه‌های همان مشتری» را می‌گرفت نه فروشگاه‌های جغرافیایی نزدیک؛ کفایت نمونه بر اساس کالاهای متمایز بود نه فروشگاه مستقل.
6. **افزودن گروهی به سبد**: اگر پاسخ Ordering آرایه `added` داشت ولی snapshot سبد تازه تغییر را نشان نمی‌داد، نتیجه به اشتباه `skipped/not_added` می‌شد.
7. **تست اعتبار مشتری** به متن انگلیسی پیام وابسته بود در حالی که پیام فارسی است.
8. **رتبه‌بندی پیشنهاد** وزن‌های قابل تنظیم و نرمال‌سازی صریح نداشت.

## ۳. علت ریشه‌ای

| مشکل | علت ریشه |
|------|----------|
| رد Confirm پس از Preview معتبر | Fingerprint روی نسخه/بدنه درخواست فرانت؛ نه روی پاسخ قطعی Preview سرور |
| خطای شعبه | عدم ارسال/انتخاب `vendorBranchId` در مسیر CheckoutProxy دستیار |
| پیشنهاد اطراف نادرست | فیلتر `UserId+CustomerId` به‌جای همسایگی جغرافیایی + معیار کفایت اشتباه |
| شکست MergeAdd | اولویت delta سبد بر `added[]` سیم Ordering وقتی refresh سبد کهنه است |
| شکست تست اعتبار | Assertion روی متن انگلیسی در برابر `CustomerErrors.InsufficientCredit` فارسی |

## ۴. تغییرات انجام‌شده (خلاصه)

### مرحله ۱ — Fingerprint و Preview
- مدل Typed `CheckoutBusinessFingerprint` + Hasher پایدار (ترتیب property/مجموعه نرمال، بدون `previewToken`/`idempotencyKey`).
- پس از Preview موفق، Fingerprint از پاسخ Ordering ساخته می‌شود.
- `methodsOnly` توکن Confirm صادر نمی‌کند؛ توکن فقط پس از Preview کامل.

### مرحله ۲ — سبد چندشعبه‌ای
- فاز `SelectingBranch`: ابتدا فهرست شعب از سبد؛ Preview قیمت‌دار فقط پس از انتخاب یک شعبه.
- کارت هر شعبه: نام شرکت/شعبه، تعداد اقلام، مبالغ، محدودیت‌ها، تعداد جایزه؛ `vendorGroups` فقط شعبه انتخاب‌شده را به‌روز می‌کند.
- Confirm بدون `vendorBranchId` با `Assistant.VendorBranchRequired` رد می‌شود؛ اقلام شعب دیگر از سبد پاک نمی‌شوند.
- مسیر زنده: `AssistantPage` + `useAssistantPanel`؛ فایل قدیمی `assistantPanel.tsx` در ریشه feature مسیر اصلی نیست (هنوز در قراردادهای منبع ذکر شده).

### مرحله ۳ — جایزه کالایی
- پارس `volumeGifts` از Preview، فاز `SelectingGifts`، فراخوانی `orderingCartVolumeGifts`، استفاده مجدد از `CheckoutVolumeGifts`، مسدود کردن Confirm تا تعیین تکلیف جایزه.
- در نبود تمام گزینه‌ها: پیام فارسی ادامه بدون جایزه؛ بدون پایین‌آوردن خودکار پله؛ اعتبارسنجی مجدد Ordering هنگام Confirm.

### مرحله ۴ — پیشنهاد جغرافیایی
- `FindNearbyActiveStoreIds` در Customers Public API.
- بازنویسی `GetNeighbourhoodBasket` با شعاع‌های قابل تنظیم و کفایت بر اساس فروشگاه مستقل.
- تنظیمات: `Ordering:NeighbourhoodBasket`.

### مرحله ۵ — رتبه‌بندی
- `AssistantSuggestionRankWeights` (پیش‌فرض ۳۰/۲۵/۱۵/۱۵/۱۰/۵).
- نرمال‌سازی امتیازها؛ `AttributeMatch` بر محبوبیت همسایگی مقدم است.
- اتصال وزن‌ها از `Assistant:Llm`.

### مرحله ۶ — افزودن گروهی
- اعتماد به `added[]` Ordering وقتی delta سبد صفر است.
- جلوگیری از GET اضافه وقتی `added/skipped` همه خطوط را پوشش می‌دهد.

### مرحله ۷ — کارایی/خلاصه‌سازی (جزئی)
- فشرده‌سازی خروجی Tool در ContextBuilder.
- سخت‌گیری بیشتر روی حذف فیلدهای موجودی شعبه از projection مدل (بدون حذف تعداد درخواستی/سبد).
- `AssistantRequestCache`، batch سقف ۱۰۰، `AssistantStockPrivacy`، `AssistantSubstituteRanker`، `LoggingAssistantTurnMetrics`.
- تست `AssistantStagePolishTests` و هم‌راستایی assertionهای projection با سیاست مجاز بودن `existingCartQuantity` / `requiredQuantity` / `baseQuantity`.

### مرحله ۸ — ثبت‌نام/Polygon/غیرفعال‌سازی
- شاهکار، پوشش Polygon، و `DeactivateMyStore` از قبل موجود بودند؛ شکاف واقعی: وضعیت uncovered/ambiguous ذخیره می‌شد اما به مشتری/ادمین نمایش داده نمی‌شد — اکنون در فهرست فروشگاه مشتری و صفحه ادمین برمی‌گردد.
- تاریخچه نسخه‌های Polygon هنوز جدول جدا ندارد (فقط آخرین outline/ناشر/زمان). تست‌های SQL پوشش نیازمند `ORDERPRO_COVERAGE_QA_SQL`؛ در این محیط اجرا نشدند.

### مرحله ۹ — تست اعتبار
- Assertion روی `CustomerErrors.InsufficientCredit.Code`؛ پیام فارسی حفظ شد.

## ۵. فایل‌های تغییرکرده (اصلی)

**Backend:**  
`CheckoutBusinessFingerprint.cs`, `CheckoutProxyCommandHandler.cs`, `AssistantCartPurchase.cs`, `AssistantSuggestionRanker.cs`, `AssistantSuggestionRankWeights.cs`, `AssistantCatalogSuggest.cs`, `AssistantRuntimeOptions.cs`, `AssistantLlmOptions.cs`, `AssistantModule.cs`, `ToolResultModelProjection.cs`, `ContextBuilder.cs`, `GetNeighbourhoodBasket*`, `NeighbourhoodBasketOptions.cs`, `FindNearbyActiveStoreIds/*`, `ICustomerApi`/`CustomerApi`, تست‌های Assistant/Customers/Checkout.

**Frontend:**  
`useAssistantPanel.ts`, `assistantCheckoutPhase.ts`, `assistantPage.tsx`, `assistantPanel.tsx`, `assistantProductSuggestions.tsx`, `parseAssistantProducts.ts`, `assistantOrderability.ts`, `assistantPurchaseReason.ts`, `customer.ts` (fa), تست‌های قرارداد assistant.

## ۶–۷. API و قراردادها

| مسیر | تغییر |
|------|--------|
| Checkout Preview دستیار | Fingerprint از پاسخ؛ `methodsOnly` بدون توکن Confirm؛ `cartRowVersion` معتبر سرور |
| Checkout Confirm دستیار | همان Fingerprint + idempotency پایدار؛ `vendorBranchId` الزامی |
| `ordering/carts/{id}/volume-gifts` | استفاده از دستیار پس از Preview کامل |
| Neighbourhood Basket | ورودی/خروجی تجمیعی با `independentStoreCount` / شعاع اعمال‌شده؛ بدون افشای هویت همسایه‌ها |
| Customers Public API | `FindNearbyActiveStoreIdsAsync` |

Migration دیتابیس جدید برای این بسته تولید نشد.

## ۸. تنظیمات جدید و پیش‌فرض

| کلید | پیش‌فرض |
|------|---------|
| `Ordering:NeighbourhoodBasket:InitialRadiusKilometers` | ۲ |
| `...:ExpandedRadiusKilometers` | ۵ |
| `...:MaximumRadiusKilometers` | ۱۰ |
| `...:MinimumIndependentStores` | ۵ |
| `...:AnalysisWindowDays` | ۹۰ |
| `...:MaximumCandidateStores` | ۲۰۰ |
| `Assistant:Llm:RankWeightRelevance` و سایر وزن‌ها | ۰.۳۰ / ۰.۲۵ / ۰.۱۵ / ۰.۱۵ / ۰.۱۰ / ۰.۰۵ |

## ۹. تست‌های اضافه‌شده/به‌روز

- `CheckoutBusinessFingerprintTests`
- توسعه `CheckoutProxyCommandHandlerTests`
- توسعه `AssistantSuggestionRankerTests` (AttributeMatch و وزن سفارشی)
- `AssistantStagePolishTests` (جایگزین، خلاصه افزودن، محرمانگی موجودی، chunk قیمت)
- به‌روزرسانی `AssistantToolResultModelProjectionTests` (حفظ qty سبد/کارتن؛ حذف موجودی شعبه)
- اصلاح `CustomerCreditTests` / `StrictCustomerCreditMigrationTests`
- قرارداد FE: `customer-assistant-checkout-integrity.test.mjs` (جایزه، شعبه، methodsOnly)

## ۱۰–۱۳. نتایج اجرا

### بک‌اند (نمونه اجراشده در این محیط)

| مجموعه | نتیجه |
|--------|--------|
| Assistant UnitTests | ۱۹۲ موفق / ۰ شکست (اجرا با MTP exe؛ handshake `dotnet test` در این محیط ناپایدار بود) |
| Customers UnitTests | ۸۷ موفق / ۰ شکست |
| Ordering UnitTests | ۳۳۵ موفق / ۰ شکست |
| تست اعتبار مشتری (فیلتر Credit) | ۲۰ موفق |

**کل راه‌حل `OrderPro.slnx`:** به دلیل قطع SSL/دسترسی Nexus (`NU1301`/`NU1900`) بازیابی کامل فقط با `nuget.org` موقت + `-p:NuGetAudit=false` ممکن بود. این تنظیم در پروژه دائمی نشد. **وضعیت بررسی امنیت وابستگی‌ها (NuGet Audit): موقتاً برای اجرای محلی غیرفعال؛ باید پس از بازگشت Nexus دوباره فعال و گزارش شود.**

### فرانت

| مورد | نتیجه |
|------|--------|
| `pnpm typecheck` | موفق |
| `node ./tests/run-contract-tests.mjs` | ۶۹۷ کل؛ ۶۹۴ موفق؛ ۰ شکست؛ ۳ skip |

### SQL / Integration
تست‌های وابسته به SQL Server آزمایشی در این محیط به‌صورت کامل اجرا نشدند (عدم اطمینان از instance آزمایشی مستقل). دلیل Skip: وابستگی محیطی SQL Server/Integration harness.

## ۱۴. اندازه‌گیری عملکرد

اندازه‌گیری p50/p95/p99 با بار واقعی Stage انجام نشد. بهبودهای کد (batch availability، جلوگیری از GET اضافه پس از add، فشرده‌سازی tool در context) از نظر طراحی کاهش تماس هستند ولی **عدد سرعت فقط پس از اندازه‌گیری Stage قابل اعلام است.**

## ۱۵. ریسک‌های باقی‌مانده

1. Nexus از دسترس خارج است؛ CI/restore سازمانی ممکن است تا رفع SSL/شبکه ناپایدار بماند.
2. سناریوی چندشعبه‌ای + جایزه + Confirm روی Stage واقعی هنوز تست دستی نشده.
3. معیارهای محبوبیت کامل (نرخ مرجوعی، شباهت نوع فروشگاه) در ranking هنوز ساده‌سازی شده‌اند؛ وزن محبوبیت عمومی (۵٪) تا اتصال سیگنال واقعی SalesAi عملاً صفر می‌ماند.
4. تخمین Token در متریک Turn بر اساس طول کاراکتر÷۴ است؛ «همان محصول بسته‌بندی متفاوت» بدون parentId کاتالوگ از brand+نام+تفاوت کارتن استنتاج می‌شود.
5. شاهکار/Polygon همپوشانی همزمان نیازمند تست Stage با سرویس واقعی.

## ۱۶. نیازمند تست Stage

- Confirm دستیار پس از Preview با نسخه سبد سرور
- سبد ۲ و ۳ شعبه‌ای + جایزه
- افزودن «یک کارتن از همه» روی داده واقعی Catalog
- پیشنهاد همسایگی با مختصات واقعی فروشگاه‌ها
- ثبت فروشگاه روی مرز Polygon و غیرفعال‌سازی فروشگاه دارای سفارش باز
- بازیابی Confirm پس از Timeout شبکه

## ۱۷. پیشنهاد تصمیم انتشار

**قابل ادغام در شاخه توسعه پس از Review، ولی انتشار Production توصیه نمی‌شود تا تست‌های Stage فهرست‌شده سبز شوند.**  
Commit/Push/Deploy انجام نشده است (مطابق محدودیت مجوز).

## ۱۸. جدول وضعیت نهایی قابلیت‌ها

| قابلیت | وضعیت قبل | تغییر انجام‌شده | تست خودکار | تست واقعی | وضعیت نهایی |
|--------|-----------|-----------------|------------|-----------|-------------|
| تأیید سفارش دستیار | دارای خطای Fingerprint | Fingerprint از Preview سرور + idempotency | پاس (واحد/قرارداد) | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| نسخه پیش‌فاکتور | ناسازگار | نسخه سرور مبنا | پاس | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| جلوگیری از سفارش تکراری | ناقص در UI | حفظ کلید + ConfirmationUnknown | پاس جزئی | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| سبد چندشعبه‌ای | ناقص در دستیار | انتخاب شعبه + vendorBranchId | پاس قرارداد | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| انتخاب جایزه | فقط Checkout عادی | SelectingGifts در دستیار | پاس قرارداد | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| پیشنهاد فروشگاه‌های اطراف | منطق نادرست | Geo + فروشگاه مستقل | پاس واحد مرتبط | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| پیشنهاد کالای موجود | موجود | فیلتر orderable + ranking | پاس | نشده | تکمیل و تست شده (واحد) |
| پیشنهاد جایگزین | موجود جزئی | حفظ مسیر Catalog substitutes | پاس جزئی | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| تخفیف واقعی | موجود | فقط DiscountConfirmed در rank/UI | پاس جزئی | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| افزودن گروهی به سبد | باگ Merge | اعتماد به added[] | پاس ۱۹۲ Assistant | نشده | تکمیل و تست شده (واحد) |
| محرمانگی موجودی | موجود | سخت‌گیری projection | پاس | نشده | تکمیل و تست شده (واحد) |
| ثبت‌نام شاهکار | اخیراً merge | بررسی؛ بدون تغییر عمده این بسته | — | نشده | نیازمند تست Stage |
| Polygon شعبه | موجود | اعتبار هندسی/همپوشانی؛ بدون جدول تاریخچه | واحد پاس؛ SQL skip | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| اتصال فروشگاه به شعبه | موجود | نمایش matched/uncovered/ambiguous | واحد/UI typecheck | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| غیرفعال‌سازی فروشگاه | موجود (`DeactivateMyStore`) | اعمال بک‌اند حفظ شد | واحد پاس | نشده | پیاده‌سازی شده و نیازمند تست Stage |
| اعتبار مشتری | تست شکسته | Assertion روی Error Code | پاس | — | تکمیل و تست شده |

</div>