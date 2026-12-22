<div dir="rtl" lang="fa">

# گزارش یکپارچه‌سازی محدوده واکشی و محاسبه تخفیف

تاریخ: ۲۲ دسامبر ۲۰۲۶  
مخزن Backend: `OrderPro.Service`  
مخزن Frontend: `Frontend`  
گزارش‌های قبلی بازنویسی نشده‌اند.

این گزارش نتیجه اجرای واقعی تغییرات و تست‌های انجام‌شده است. هر جا اندازه‌گیری یا SQL Server در دسترس نبوده، همان محدودیت ثبت شده است.

## ۱. معماری قبل و بعد

### قبل

تعیین محدوده تخفیف بین Handlerها پخش بود. بخشی از مسیرها گروه مشتری و فروشگاه را از درخواست می‌گرفتند. مسیر عمومی همه طرح‌های جاری را بارگذاری می‌کرد و بعد طرح غیرعمومی را در حافظه کنار می‌گذاشت. فهرست طرح موبایل شرکت پخش را بعد از بارگذاری طرح‌ها دوباره از Customers می‌خواند. کوئری کاندیدا جدول `DiscountCustomers` را برای همه طرح‌های جاری گروه می‌کرد.

### بعد

قرارداد مشترک داخل Engagement.Application اضافه شد:

- `DiscountEvaluationContext`
- `DiscountEvaluationPurpose`
- `DiscountScopeState` با مقادیر `Unrestricted`، `Resolved`، `Empty`، `Invalid`، `Failed`
- `IDiscountEvaluationContextResolver`

Resolver از Public API ماژول‌های Customers و Catalog استفاده می‌کند و به DbContext ماژول دیگر دست نمی‌زند. مجموعه خالی شعب به معنی همه شعب نیست. فروشگاه بدون شعبه معتبر وضعیت `Empty` می‌گیرد و `LoadRunningAsync` بدون خواندن همه طرح‌ها آرایه خالی برمی‌گرداند.

مسیر کارت محصول Catalog همچنان مخاطب را سمت سرور در `CatalogStorefrontScope` تعیین می‌کند و همان را به پیش‌نمایش Engagement می‌دهد. Engagement برای همان کارت دوباره Catalog را صدا نمی‌زند تا زنجیره Catalog → Engagement → Catalog ساخته نشود.

موتور مالی `DiscountEngine`، تخصیص مبلغ، کارتن، مالیات و رزرو تغییر نکرده‌اند.

### وابستگی

<pre dir="rtl" style="text-align:right; white-space:pre-wrap">
Catalog.Application → Customers.PublicApi + Engagement.PublicApi
Engagement.Application → Customers.PublicApi + Catalog.PublicApi + Pricing.PublicApi + Ordering.PublicApi
Ordering.Application → Engagement.PublicApi
Customers.Infrastructure → CustomerApi scoped cache
</pre>

وابستگی چرخه‌ای جدید در تست معماری سراسری دیده نشد. `OrderPro.ArchitectureTests` در اجرای رسمی پاس شد.

## ۲. فایل‌های تغییرکرده

| فایل | مشکل قبلی | تغییر انجام‌شده | اثر |
|---|---|---|---|
| `DiscountSchemeLoader.cs` | `IN @Ids` بدون سقف امن در همه مسیرها یکسان نبود؛ ترتیب بعد از ادغام بسته‌ها تضمین نمی‌شد | بسته‌بندی ۲۰۰۰، رزرو ۱۶ پارامتر، حذف شناسه تکراری، مرتب‌سازی سراسری `Priority DESC, Id ASC`، توقف روی وضعیت Empty/Invalid/Failed | طرح به‌خاطر سقف پارامتر حذف نمی‌شود |
| `DiscountCandidateSql.cs` | گروه کردن کل `DiscountCustomers` در مرحله کاندیدا | مخاطب مستقیم به مرحله دوم روی شناسه‌های باقی‌مانده منتقل شد؛ فیلتر طرح عمومی قبل از بارگذاری جزئیات | طرح مشتری دیگر عمومی حساب نمی‌شود و جزئیات طرح غیرعمومی برای API عمومی خوانده نمی‌شود |
| `DiscountEvaluationContext*.cs` و Resolver | قرارداد قبلی Store و شعبه و Offer را نداشت | محدوده سرور از مشتری، فروشگاه، گروه، شعبه و مالک کالا ساخته می‌شود | Handlerها مراحل یکسان را تکرار نمی‌کنند |
| `GetAmazingProductCandidatesQueryHandler.cs` | گروه از Request خوانده می‌شد | گروه و شعبه از Resolver؛ `vendorIds` فقط اشتراک با شرکت‌های مجاز فروشگاه | نبود گروه در فرانت طرح را خراب نمی‌کند |
| `GetMobilePromotionsQueryHandler.cs` | شرکت پخش قبل از کاندیدا اعمال نمی‌شد و بعد دوباره خوانده می‌شد | محدوده Resolver قبل از LoadRunning؛ شعب و شرکت‌ها از همان محدوده | فیلتر عرضه قبل از صفحه‌بندی |
| `GetProductSchemesQueryHandler.cs` | مسیر فروشگاه به داده کلاینت وابسته بود | مالک کالا، دسته و تعداد کارتن از محدوده سرور | طرح کالای دیگر یا شرکت دیگر نمایش داده نمی‌شود |
| `GetPromotions` / `GetDiscountHints` / `GetUpsellPitches` | همه طرح‌های جاری بارگذاری می‌شد | `PublicAudienceOnly` در SQL کاندیدا | فقط طرح بدون محدودیت مشتری، گروه مشتری و گروه فروشگاه |
| `PreviewProductPrice*` و `PriceCart` | endpoint عمومی گروه را از بدنه می‌گرفت | با `ResolveAudienceFromServer` گروه از Customers خوانده می‌شود | گروه جعلی کلاینت مبنای محاسبه HTTP نیست |
| `GetHomepageQueryHandler.cs` | پیوند دسته برای هر Section جدا و بدون سقف پارامتر | یک کوئری برای همه نوادگان، با بسته ۲۰۰۰تایی | خواندن تکراری متادیتای دسته کم شد |
| `CustomerApi.GetDiscountAudienceAsync` | مخاطب در همان درخواست تکرار می‌شد | Cache فقط برای پاسخ موفق، با کلید کاربر/مشتری/فروشگاه | پاسخ ناموفق Cache نمی‌شود |
| `useProductDiscountProgress.ts` | فراخوانی جداگانه discount-audience و ارسال گروه | فقط شناسه مشتری، فروشگاه، کالا و سبد | فرانت گروه را تعیین نمی‌کند |
| `customers.store.ts` | تعویض مشتری یا فروشگاه Cache قبلی را نگه می‌داشت | `clearCustomerQueries` بعد از تعویض | نتیجه مشتری یا فروشگاه قبلی بازنویسی نمی‌شود |

## ۳. ماتریس فیلتر قبل و بعد

محل فیلتر: SQL یعنی قبل از بارگذاری جزئیات طرح. سرور یعنی Public API. موتور یعنی ارزیابی نهایی.

| مسیر | مشتری | فروشگاه | شعبه | شرکت پخش | محصول | مخاطب | نتیجه بعد از تغییر |
|---|---|---|---|---|---|---|---|
| Homepage | سرور Catalog | سرور Catalog | عرضه شعبه فروشگاه | مالک Catalog | کالاهای Section | گروه سرور Catalog | یک بار دسته و قیمت برای کالای تکراری Section |
| Products / By Ids / Details | سرور Catalog | سرور Catalog | Resolver عرضه Catalog | `Product.VendorId` | صفحه جاری | گروه سرور | پیش‌نمایش شکست‌خورده با وضعیت `failed` مشخص می‌شود |
| Product Schemes | Resolver | Resolver | Offer همان شعبه | مالک کالا | همان کالا | گروه سرور | دسته و کارتن از Catalog |
| Mobile Promotions | Resolver | Resolver | شعب Resolver | شرکت‌های Resolver | عرضه بعد از کاندیدا | گروه سرور | صفحه‌بندی بعد از فیلتر عرضه |
| Amazing | Resolver | Resolver | شعبه اعتبارسنجی‌شده | اشتراک vendorIds با فروشگاه | کاندیدای طرح | گروه سرور، نه Request | نتیجه خالی به کل کاتالوگ تبدیل نمی‌شود |
| Price preview / Price cart HTTP | کاربر جاری | StoreId درخواست اگر ارسال شود | از خطوط قیمت | از خطوط | خطوط درخواست | گروه سرور وقتی CustomerId هست | گروه بدنه نادیده گرفته می‌شود |
| Promotions / Hints / Upsell عمومی | ندارد | ندارد | ندارد | ندارد | ندارد | فقط طرح بدون محدودیت مخاطب | جزئیات طرح هدفمند بارگذاری نمی‌شود |
| Cart / Checkout / Suggestions | Ordering از Customers | سبد سرور | شعبه سبد | مالک خط | خطوط سبد | گروه سرور Ordering | منطق مالی قبلی حفظ شد |
| Assistant | از APIهای موجود سفارش و کاتالوگ | همان محدوده سبد | همان | همان | همان | موتور موجود | منطق تخفیف جدا داخل ابزار ساخته نشد |

ماتریس قبل: Amazing گروه را از Request می‌خواند. Mobile promotions شرکت پخش را قبل از کاندیدا نمی‌فرستاد. API عمومی همه طرح‌ها را بارگذاری می‌کرد. Preview HTTP گروه کلاینت را مبنا می‌گرفت.

## ۴. کاهش حجم پردازش

اندازه‌گیری شمارنده‌ای روی Stage یا SQL واقعی انجام نشد، چون `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` تنظیم نیست و سرویس Stage در این محیط اجرا نشد. اعداد زیر مشاهده کد است، نه درصد اندازه‌گیری‌شده.

| شاخص | قبل | بعد | درصد کاهش |
|---|---|---|---|
| طرح کاندیدای API عمومی | همه طرح‌های جاری، بعد فیلتر حافظه | فقط طرح بدون ردیف مخاطب | اندازه‌گیری نشد |
| اسکن `DiscountCustomers` در SQL کاندیدا | گروه روی طرح‌های جاری | فقط شناسه‌های باقی‌مانده، دسته‌ای | اندازه‌گیری نشد |
| خواندن شعب در فهرست طرح موبایل | بعد از بارگذاری طرح، دوباره از Customers | از محدوده همان درخواست | یک فراخوانی تکراری حذف شد |
| پیوند دسته Homepage | قبلاً به یک کوئری گروهی تبدیل شده بود | همان، با بسته ۲۰۰۰ | سقف پارامتر دسته پوشش داده شد |
| فراخوانی discount-audience در صفحه کالا | یک GET جدا | حذف شد | یک فراخوانی فرانت حذف شد |
| حافظه و زمان | اندازه‌گیری نشده | اندازه‌گیری نشده | اعلام نمی‌شود |

## ۵. عملکرد

Benchmark قبل و بعد و p95 اجرا نشد. API در این محیط بالا نیامد و داده یکسان Stage در دسترس نبود. اهداف ۸۰۰ و ۵۰۰ میلی‌ثانیه معیار ارزیابی هستند و محقق‌شدن آن‌ها اعلام نمی‌شود.

اگر بعداً Execution Plan نشان دهد اسکن `DiscountCustomers` هنوز گلوگاه است، ایندکس جدید فقط پیشنهاد خارج از محدوده است و در این تغییر ساخته نشد.

## ۶. تست‌ها

| ماژول | کل | موفق | ناموفق | اجرا نشده |
|---|---|---|---|---|
| Engagement UnitTests | ۲۲۳ | ۲۲۳ | ۰ | ۰ |
| Engagement ArchitectureTests | ۲۷ | ۲۷ | ۰ | ۰ |
| Catalog UnitTests | ۱۲۴ | ۱۲۴ | ۰ | ۰ |
| Ordering UnitTests | ۳۹۴ | ۳۹۴ | ۰ | ۰ |
| Customers UnitTests | ۹۳ | ۹۳ | ۰ | ۰ |
| کل solution | ۲۲۴۴ | ۲۲۰۳ | ۰ | ۴۱ skipped |
| Frontend typecheck | اجرا شد | پاس | ۰ | ۰ |
| Frontend contract tests | ۷۶۷ | ۷۶۴ | ۰ | ۳ skipped |
| Frontend lint | اجرا شد | پاس | ۰ | ۰ |

دستور رسمی Backend:

<pre dir="rtl" style="text-align:right; white-space:pre-wrap">
dotnet restore OrderPro.slnx --source https://api.nuget.org/v3/index.json --ignore-failed-sources
dotnet build OrderPro.slnx -c Release --no-restore
dotnet test --solution OrderPro.slnx -c Release --max-parallel-test-modules 3 --no-build
</pre>

Restore از Nexus به‌خاطر خطای SSL شکست می‌خورد. Restore با nuget.org و `--ignore-failed-sources` انجام شد. `Nuget.config` تغییر نکرد.

۴۱ تست skipped به‌خاطر نبود SQL Server آزمایشی است، از جمله:

- `DiscountCandidateParitySqlTests`
- `DiscountAudienceLoaderSqlTests`
- `CartonTierLoadingSqlTests`
- تست‌های پیشنهاد سبد Ordering

تست واحد ثابت کرد بسته ۲۰۰۰ به‌اضافه ۱۶ پارامتر رزرو از ۲۱۰۰ بیشتر نیست و SQL کاندیدای عمومی ردیف مخاطب را قبل از جزئیات حذف می‌کند. این به‌تنهایی رفتار واقعی سقف پارامتر SQL Server را ثابت نمی‌کند.

تست محدوده خالی فروشگاه ثابت کرد وضعیت Empty به فیلتر آزاد شرکت پخش تبدیل نمی‌شود.

## ۷. موارد باقی‌مانده

- تست یکپارچه SQL برای تعداد شناسه ۰ تا ۱۰۰۰۰ اجرا نشد. رفع سقف ۲۱۰۰ در کد هست، ولی روی SQL Server واقعی مشاهده نشد.
- p95، Logical Reads، حافظه و CPU قبل و بعد اندازه‌گیری نشد.
- Graphify نصب نیست؛ گراف وابستگی به‌روز نشد.
- کارت محصول Catalog از Resolver جدید Engagement استفاده نمی‌کند. دلیل: جلوگیری از بازگشت Catalog به Engagement و دوباره به Catalog. مخاطب کارت همچنان سمت سرور Catalog تعیین می‌شود.
- وضعیت و کالاهای طرح موبایل هنوز `GetStorefrontAudienceAsync` را مستقیم صدا می‌زنند. این منبع سرور است و گروه کلاینت نیست. انتقال آن‌ها به Resolver انجام نشد تا رفتار وضعیت سبد بازنویسی نشود.
- پیشنهاد سبد، Checkout و Reorder منطق قبلی خود را حفظ کردند. بازنویسی آن‌ها انجام نشد.
- `LoadRunningAsync` در وضعیت `Failed` فعلاً آرایه خالی برمی‌گرداند. Handlerهایی که Resolver را صدا می‌زنند قبل از Loader خطا را برمی‌گردانند. مسیر پیش‌نمایش کارت در شکست، وضعیت `failed` می‌گذارد و فرانت آن را «بدون تخفیف قطعی» تفسیر نمی‌کند.
- مسیر HTTP داخلی پیش‌نمایش همچنان گروه را از فراخواننده داخلی می‌گیرد. مسیر عمومی گروه را از سرور جایگزین می‌کند.
- اگر `StoreId` در پیش‌نمایش عمومی ارسال نشود، گروه فروشگاه خالی می‌شود و طرح گروه فروشگاه اعمال نمی‌شود. کلاینت سفارش `storeId` سبد را می‌فرستد.
- سازگاری مبلغ بین Homepage، سبد و Checkout روی داده واقعی مقایسه نشد.
- پس از انتشار Stage باید خطای `too many parameters` با Trace قبلی دوباره بررسی شود و زمان APIها با همان داده قبل از تغییر مقایسه شود.

</div>
