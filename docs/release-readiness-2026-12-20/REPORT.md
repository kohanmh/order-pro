# گزارش اصلاح مشکلات باقی‌مانده و آمادگی انتشار

تاریخ: ۲۰ دسامبر ۲۰۲۶  
دامنه: `OrderPro.Service` و `Frontend`  
وضعیت انتشار: **Not Ready**

این گزارش جایگزین گزارش‌های قبلی نیست. Merge یا Deployment انجام نشده است. مدت اعتبار Token تغییر نکرده است. ایندکس‌های `DiscountCustomers` بررسی، ایجاد، حذف یا تغییر داده نشده‌اند. تخفیف تسهیمی پیاده‌سازی نشده است.

## ۱. وضعیت اولیه و نهایی Git

| مورد | Backend | Frontend |
| --- | --- | --- |
| Branch | `develop` | `develop` |
| Commit مبنا | `166a2f7d` | `3127b32b` |
| وضعیت اولیه | تمیز | تمیز |
| وضعیت فعلی | تغییرات محلیِ Commitنشده | تغییرات محلیِ Commitنشده |

خطوط اضافه‌شده و حذف‌شده نسبت به HEAD، شامل فایل‌های جدید:

| مخزن | فایل تغییرکرده | فایل جدید | خطوط اضافه | خطوط حذف |
| --- | --- | --- | --- | --- |
| Backend | ۲۲ | ۵ | ۹۲۱ | ۱۸۱ |
| Frontend | ۵ | ۲ | ۲۰۳ | ۴۲ |

فایل‌های جدید Backend:

- `src/Modules/Engagement/src/OrderPro.Modules.Engagement.Application/Abstractions/Discounts/DiscountAudienceClassification.cs`
- `src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/Discounts/DiscountAudienceClassificationTests.cs`
- `src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Queries/GetCartDiscountSuggestions/CartSuggestionBranchGuard.cs`
- `src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Queries/GetCartDiscountSuggestions/CartSuggestionTelemetry.cs`
- `src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/Carts/CartSuggestionBranchGuardTests.cs`

فایل‌های جدید Frontend:

- `apps/admin-web/src/utils/discount-name-percent.ts`
- `tests/discount-name-percent.test.mjs`

## ۲. مشکلات شناسایی و اصلاح‌شده

| اولویت | مشکل | علت دقیق | فایل | تغییر انجام‌شده | وضعیت |
| --- | --- | --- | --- | --- | --- |
| P0 | کندی بارگذاری طرح‌ها | کاندیداها دیر محدود می‌شدند و مخاطب با دو کوئری تکراری خوانده می‌شد | `DiscountSchemeLoader.cs`، `DiscountCandidateSql.cs` | محدودسازی قبل از جزئیات، حذف شناسه تکراری، عدم اجرای SQL بدون کاندیدا، یک کوئری گروهی مخاطب فقط برای شناسه‌های کاندیدا، حافظه همان درخواست، کش محدود به همان طرح | Implemented؛ زمان Stage اندازه‌گیری نشد |
| P0 | عمومی شدن طرح اختصاصی | حذف مخاطب قبلی می‌توانست پیش از درج مخاطب جدید دیده شود | `DiscountRepository.cs` | درج مخاطب جدید، سپس حذف موارد خارج از مجموعه، داخل تراکنش به‌روزرسانی؛ Cache فقط پس از Commit | Implemented در مسیر پنل؛ Job خارجی مشاهده نشد |
| P1 | محدوده شرکت پخش در Product Schemes | `vendorIds` خالی به Scope داده می‌شد | `GetProductSchemesQueryHandler.cs`، قرارداد Product Facts | `VendorId` از Catalog خوانده می‌شود، شعبه فروشگاه کنترل می‌شود، Scope فقط کالای جاری است | Implemented |
| P1 | Telemetry صفر | `Begin` داخل متد Async به فراخواننده برنمی‌گشت | `DiscountSchemeLoadTelemetry.cs` و Handlerها | Scope در فراخواننده، Snapshot قبل از پایان، شمارنده Thread-safe، وضعیت unavailable به‌جای صفر ساختگی | Implemented |
| P1 | شعبه نامعتبر پیشنهاد سبد | فیلتر شعبه قبل از اعتبارسنجی پاسخ خالی موفق می‌ساخت | `GetCartDiscountSuggestionsQueryHandler.cs` | اعتبار شعبه قبل از پاسخ خالی و قبل از Candidate، Pricing و Inventory | Implemented؛ تست یکپارچه به‌خاطر نبود SQL اجرا نشد؛ تست واحد Guard موفق شد |
| P1 | شمارنده تخمینی پیشنهاد سبد | Batch موجودی با فرمول ثابت حساب می‌شد | `InventoryApi.cs`، Handler پیشنهاد | تعداد Batch واقعی از خود Lookup | Implemented |
| P0 | پنج تست ناموفق Backend | پارامتر کاتالوگ، Batch مربوط به Schema، Fake فروشگاه، ترتیب کنترل شعبه | تست‌های Catalog، Checkout، Gift، Suggestions | پارامتر و Schema و قرارداد فروشگاه اصلاح شد؛ Assertion ضعیف نشد | سورس اصلاح شد؛ اجرای SQL روی این ماشین ممکن نبود |
| P1 | تست متن فارسی Admin | علامت درصد فارسی داخل Regex کامپوننت | `discount-name-percent.ts` | استخراج درصد به Utility با Unicode Escape منتقل شد؛ مقدار صفر پاداش ثابت به‌عنوان درصد حساب نمی‌شود | Verified |
| P1 | ثبت Claim در خروجی JWT | `Console.WriteLine` مقدار Claim را چاپ می‌کرد | `JwtBearerConfigureOptions.cs` | چاپ Claim حذف شد؛ اعتبارسنجی Session حفظ شد | Implemented |

## ۳. تغییرات دیتابیس

| فایل یا Migration | علت | اثر | روش بازگشت | وضعیت آزمایش |
| --- | --- | --- | --- | --- |
| هیچ Migration جدیدی ساخته نشد | محدودیت این مأموریت | ساختار جدول تغییر نکرد | لازم نیست | اجرا نشد |
| `scripts/discount-performance/06-AtomicDiscountAudiencePublish.sql` | راهنمای انتشار اتمیک برای Job خارجی | فقط خواندنی؛ داده را تغییر نمی‌دهد | لازم نیست | روی SQL اجرا نشد |

ایندکس `DiscountCustomers` و Columnstore آن دست نخورده ماند.

## ۴. نتیجه تست‌ها

اعداد مبنای تاریخی با اجرای جدید یکی نیستند و جدا گزارش می‌شوند.

| پروژه | مبنای تاریخی | اجرای جدید | موفق | ناموفق | اجرا نشده |
| --- | --- | --- | --- | --- | --- |
| Backend | ۲۱۵۰ کل، ۵ ناموفق، ۵ اجرا نشده | ۲۱۶۰ | ۲۱۱۹ | ۰ | ۴۱ |
| Frontend | ۷۵۸ کل، ۱ ناموفق، ۲ اجرا نشده | ۷۶۱ | ۷۵۹ | ۰ | ۲ |
| TypeScript | موفق | `pnpm typecheck` | موفق | ۰ | ۰ |
| Lint Frontend | گزارش نشده | `pnpm lint` | موفق | ۰ | ۰ |
| Build Admin | گزارش نشده | موفق | موفق | ۰ | ۰ |
| Build Customer Web | گزارش نشده | `Exported: dist/production` | موفق | ۰ | ۰ |

تست‌های جدید این کار:

- طبقه‌بندی مخاطب: ۲
- Guard شعبه پیشنهاد: ۵
- وضعیت فروشگاه در Checkout: ۱ تست ناموجود بودن وضعیت اضافه شد
- استخراج درصد نام طرح: ۳

تست ناموفق قبلی Frontend اصلاح شد و در اجرای آخر پاس شد: `apps UI sources must not embed Persian string literals`.

۴۱ تست Backend اجرا نشد، چون SQL Server، LocalDB و Docker در این ماشین در دسترس نبود. دلایل:

- `ORDERPRO_ORDERING_TEST_SQLSERVER` تنظیم نشده: تست جلوگیری از سفارش تکراری، پیشنهاد سبد از جمله رد شعبه نامعتبر، و سفارش جایزه حجمی
- `ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER` تنظیم نشده: شمارش فیلتر کاتالوگ و چند تست SQL دیگر Catalog
- `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` تنظیم نشده: مخاطب، پله و بارگذاری طرح
- `ORDERPRO_COVERAGE_QA_SQL` تنظیم نشده: ثبت فروشگاه، پرونده مشتری موجود، اجاره Checkout، پوشش شعبه
- `ORDERPRO_RUN_LOCALDB_MIGRATION_TEST` تنظیم نشده و LocalDB نصب نیست: Migration مربوط به FieldSales
- یک تست رزرو موجودی جایزه نیز به‌خاطر نبود SQL رد شد

دو تست Frontend به‌خاطر نبود `docs/migration/django-surface-inventory.json` و `docs/migration/experience-parity-matrix.json` Skip شدند. مسیرهای `D:\Projects\...` روی این ماشین وجود نداشت. فایل ساختگی ساخته نشد.

تست تطبیق مجوز با `ORDERPRO_BACKEND_ROOT` اجرا و موفق شد.

E2E مرورگر اجرا نشد. Playwright به سرور محلی و مرورگر نیاز دارد و در این نوبت اجرا نشد. رفتار UI فقط با تست قرارداد، Typecheck و Build بررسی شد.

## ۵. مقایسه Performance

| API | زمان قبل | زمان بعد | درصد تغییر | p95 | p99 |
| --- | --- | --- | --- | --- | --- |
| همه APIهای هدف | فقط نمونه‌های تاریخی Stage در صورت‌مسئله | اندازه‌گیری نشد | قابل محاسبه نیست | اندازه‌گیری نشد | اندازه‌گیری نشد |

علت: نسخه مستقر Stage در این محیط در دسترس نبود و سرویس محلی هم بالا نیامد. Timeout افزایش داده نشد و هیچ کنترل مالی برای سرعت حذف نشد. رسیدن به اهداف p95 تأیید نشده است.

## ۶. مقایسه پردازش داخلی

| شاخص | قبل | بعد |
| --- | --- | --- |
| تعداد SQL Command بارگذاری طرح | در لاگ تاریخی صفر گزارش می‌شد | شمارنده واقعی در محل اجرا ثبت می‌شود؛ عدد Stage بعد از تغییر موجود نیست |
| استعلام مخاطب | دو کوئری جدا برای فهرست محدود و تطبیق مشتری | یک کوئری گروهی فقط برای شناسه‌های کاندیدا |
| Candidate قبل از جزئیات | جزئیات برای مجموعه بزرگ‌تر | ابتدا شناسه، سپس جزئیات همان شناسه‌ها |
| Batch موجودی پیشنهاد | فرمول تخمینی | شمارش واقعی Lookup |
| Quote پیشنهاد | زمان پایه در لاگ صفر ثابت بود | زمان واقعی همان فراخوانی Quote ثبت می‌شود؛ پایه و پیشنهاد در یک Batch هستند |
| طرح بارگذاری‌شده و پیشنهاد معتبر | نمونه Stage قبلی | پس از تغییر روی Stage شمرده نشد |

## ۷. پاسخ به سؤالات بیزینسی

- مشتری فقط طرح مجاز خودش را می‌بیند؟ در سورس، نبود ردیف مشتری فعلی طرح محدود را عمومی نمی‌کند. تست SQL مخاطب روی این ماشین اجرا نشد. وضعیت: Implemented، تأیید SQL و Stage انجام نشد.
- طرح اختصاصی هنگام Import عمومی نمی‌شود؟ مسیر پنل مخاطب را قبل از حذف قبلی و داخل تراکنش ذخیره می‌کند. Job خارجی مشاهده نشد؛ اصلاح آن تأییدشده اعلام نمی‌شود.
- پیشنهاد سبد فقط برای شعبه معتبر است؟ بله در Handler. شعبه خالی، منتسب‌نشده یا غایب از سبد با `CartErrors.InvalidSuggestionBranch` رد می‌شود و Candidate خوانده نمی‌شود. تست یکپارچه Skip شد؛ تست واحد Guard موفق بود.
- کالای ناموجود نامرتبط پیشنهاد دیگران را حذف نمی‌کند؟ منطق `DiscountSuggestionStock` همین را پوشش می‌دهد و تست واحد موجود موفق بود. تست یکپارچه سبد Skip شد.
- نزدیک‌ترین پله قابل خرید پیشنهاد می‌شود؟ انتخاب و رتبه‌بندی موجود حفظ شد و سقف ۱۰ پیشنهاد باقی است. اجرای یکپارچه پیشنهاد روی SQL این ماشین انجام نشد.
- حداکثر ۱۰ پیشنهاد معتبر نمایش داده می‌شود؟ `DefaultMaxSuggestions = 10` حفظ شد.
- مبلغ تخفیف، قیمت و مالیات در پیشنهاد سازگار است؟ پاسخ پیشنهاد مبلغ ناخالص، صرفه‌جویی و تغییر قابل پرداخت را از Quote سرور می‌گیرد و UI مالیات را جدا نشان می‌دهد. اندازه‌گیری مالی روی Stage انجام نشد.
- سفارش تکراری ایجاد نمی‌شود؟ منطق Idempotency حفظ شد و خطای ساخت Schema تست اصلاح شد. خود تست به‌خاطر نبود SQL Skip شد.
- انتخاب جایزه به ثبت صحیح سفارش منجر می‌شود؟ Fake فروشگاه با قرارداد `WithActiveStoreAsync` هم‌خوان شد. تست یکپارچه جایزه Skip شد. تست واحد غیرفعال بودن و ناموجود بودن وضعیت فروشگاه موفق بود.
- فروشگاه غیرفعال سفارش جدید ندارد؟ Checkout و Reorder از `WithActiveStoreAsync` استفاده می‌کنند. تست Lease فروشگاه Skip شد.
- سفارش قبلی فروشگاه غیرفعال قابل مشاهده و تحویل است؟ در این نوبت مسیر خواندن سفارش قبلی روی دیتابیس اجرا نشد. کنترل جدید جلوی خواندن سفارش قبلی را نمی‌گیرد.
- دستیار فقط کالای قابل خرید پیشنهاد می‌دهد؟ تست‌های واحد Assistant در اجرای کامل Backend موفق بودند. سناریوی زنده گفتگو اجرا نشد.
- موجودی واقعی شعبه به مشتری نمایش داده نمی‌شود؟ Projection و تست‌های حریم موجودی Assistant موفق بودند و عدد موجودی را از خروجی مدل حذف می‌کنند.

## ۸. وضعیت هر قابلیت

| قابلیت | وضعیت |
| --- | --- |
| بهینه‌سازی نرم‌افزاری بارگذاری طرح | Implemented |
| محدوده Vendor در Product Schemes | Implemented |
| تفکیک طرح عمومی و اختصاصی | Implemented |
| انتشار اتمیک مخاطب در پنل | Implemented |
| اصلاح Job خارجی Import | Requires External Integration |
| Telemetry واقعی | Implemented |
| رد شعبه نامعتبر پیشنهاد | Implemented؛ Verified در تست واحد؛ تست یکپارچه Blocked |
| موجودی، Batch قیمت و سقف ۱۰ پیشنهاد | Implemented در سورس موجود؛ تست یکپارچه Blocked |
| UI وضعیت پیشنهاد سبد | Implemented؛ Verified با تست قرارداد و Build |
| هشدار درصد نام طرح | Verified |
| تست‌های SQL کاتالوگ، سفارش تکراری و جایزه | Blocked |
| ثبت‌نام، شاهکار، فروشگاه و Polygon | تست واحد/یکپارچه موجود اجرا شد یا به‌خاطر SQL Skip شد؛ تغییر جدید لازم دیده نشد |
| دستیار فروش | تست واحد Verified؛ گفتگوی زنده Not Tested |
| مدت Token سی و چهل‌وپنج روز | تغییر داده نشد |
| Graphify | Blocked؛ دستور `graphify` نصب نیست |
| Performance Stage | Not Tested |
| استقرار | Requires Deployment |

## ۹. Graphify

دستور `graphify` در PATH این ماشین وجود ندارد. گراف به‌روز نشد و فایل خروجی جدیدی ساخته نشد.

## ۱۰. بازبینی احراز هویت

مقادیر Realm دست نخورده ماند:

- `accessTokenLifespan = 2592000` معادل ۳۰ روز
- `ssoSessionIdleTimeout = 3888000` معادل ۴۵ روز
- `ssoSessionMaxLifespan = 3888000` معادل ۴۵ روز

Backend پس از اعتبار امضا، Session لغوشده و Security Stamp را کنترل می‌کند. غیرفعال شدن کاربر Sessionها را لغو و Stamp را عوض می‌کند؛ درخواست بعدی باید رد شود، به شرط آن‌که Session در Cache موجود باشد. چاپ Claim از مسیر JWT حذف شد.

ریسک باقی‌مانده: Token سی‌روزه اگر لغو Session به Cache نرسد، تا انقضا معتبر می‌ماند. این سیاست بدون تأیید صاحب محصول تغییر نکرد. پیشنهاد مدت کوتاه‌تر فقط پیشنهاد است و اعمال نشد.

## ۱۱. تصمیم نهایی انتشار

**Not Ready**

موانع:

1. تست‌های SQL مالی، شعبه، جایزه، ثبت فروشگاه و Polygon روی دیتابیس آزمایشی مستقل اجرا نشدند. اثر: صحت سفارش تکراری، موجودی و مخاطب روی SQL تأیید نشده است. اقدام: فراهم کردن SQL Server آزمایشی مستقل و اجرای همان تست‌ها بدون اتصال به Stage یا Production.
2. زمان پاسخ APIها بعد از تغییر روی Stage اندازه‌گیری نشد. اثر: هدف p95 اثبات نشده است. اقدام: اندازه‌گیری مجاز و تدریجی روی محیط اختصاصی.
3. Import خارجی مخاطب مشاهده نشد. اثر: اگر Job هنوز مخاطب را بعد از فعال‌سازی بنویسد، پنجره عمومی باقی می‌ماند. اقدام: اجرای راهنمای اتمیک توسط تیم انتقال و مشاهده نتیجه.
4. Graphify نصب نیست. اثر: گراف وابستگی به‌روز نیست.
5. مدارک مهاجرت Django موجود نیست. اثر: دو تست تطبیق Skip ماندند.
6. تغییرات Commit و مستقر نشده‌اند. تأیید عملیاتی Stage وجود ندارد.

بدون اجرای تست SQL، اندازه‌گیری Stage و استقرار، نسخه برای Production آماده اعلام نمی‌شود.
