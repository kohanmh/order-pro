# گزارش یکسان‌سازی تجاری دستیار و Customer

## ۱. نسخه و برنچ
- Backend: `OrderPro.Service`، برنچ `develop`، HEAD `44360245` به‌علاوه تغییرات محلی این کار. Commit و Push انجام نشده است.
- Frontend: `Frontend`، برنچ `develop`، HEAD `c24c201fb` به‌علاوه تغییرات محلی کارت کالا. Commit و Push انجام نشده است.
- Graphify در محیط موجود نبود. وابستگی‌ها از سورس و Public API خوانده شد و با نقشه معماری Customer تطبیق داده شد.
- دیتابیس Production و Stage تغییر نکرد. Migration و ایندکس جدید ایجاد نشد.

## ۲. مشکلات شناسایی‌شده
- رضایت ابزار با زیررشته تصمیم می‌گرفت؛ «اضافه نکن»، «دارد»، «فیلتر» و سؤال به‌اشتباه مجوز نوشتن می‌شد.
- نبود مجوز یا ابزار ناشناخته به مجاز بودن پیش‌فرض منجر می‌شد.
- پاسخ خالی `{}` موفق شمرده می‌شد.
- ورودی آرایه و `terms_days` رشته‌ای استثنا می‌داد.
- پیش‌نمایش قیمت Engagement برای هر سطر `VendorId` را null می‌فرستاد.
- `suggest_promoted_repeats` از مسیر عمومی promotions استفاده می‌کرد و خریدپذیری را با جست‌وجوی متن `orderable` می‌سنجید.
- `get_cart_discount_hints` فقط مبلغ و تعداد را به hints عمومی می‌فرستاد.
- مسیرهای Checkout دستیار فقط `customer-assistant:write` داشتند.
- `fill_shelf_from_filters` در نبود فیلتر عبارت ساختگی «کالا» جست‌وجو می‌کرد و Schema تعداد و شناسه‌های واقعی Catalog را نداشت.
- خریدپذیری فقط با ProductId ذخیره می‌شد.
- نشست ویزیتور همیشه `isVisitorSession: false` بود.
- `CustomerCommerceScope` ساخته می‌شد ولی روی درخواست نگه داشته نمی‌شد. خطای `GetOrderableBranchesAsync` به فهرست خالی تبدیل می‌شد، در حالی که Pricing همان خطا را رد می‌کند.
- شناسه شرکت پخش ارسال‌شده توسط مدل با شعب مجاز فروشگاه دوباره تطبیق داده نمی‌شد.
- پیش‌نمایش تخفیف مخاطب مشتری را دوباره از Customers می‌خواند.
- get_credit_terms هنوز حساب اعتبار را با HTTP می‌خواند، در حالی که کیف پول از IFinanceApi می‌آید.
- پر کردن قفسه از فهرست پیشنهاد قبلی discountConfirmed=true را بدون استعلام Catalog و Engagement می‌ساخت.

## ۳. علت ریشه‌ای
دستیار برای بخشی از تصمیم‌های تجاری منبع جدا یا تفسیر مدل داشت، در حالی که Customer از سرویس‌های Catalog، Pricing، Engagement، Ordering و Customers استفاده می‌کند. محدوده خرید یک‌بار محاسبه می‌شد ولی ابزارهای همان درخواست از آن استفاده نمی‌کردند.

## ۴. تغییرات انجام‌شده
- رضایت با عبارت کامل، نفی و سؤال کنترل می‌شود. تأیید کوتاه فقط به آخرین پیام قبلی وصل است.
- مجوز ناموجود یا خالی همه ابزارها را می‌بندد. ابزار ناشناخته مجوز ندارد.
- موفقیت ابزار برای پاسخ خالی، سفارش، پیشنهاد تخفیف و تغییر سبد جدا تفسیر می‌شود.
- VendorId هر کالا از `CatalogProductDiscountFacts` به پیش‌نمایش Engagement می‌رود.
- تکرارهای دارای تخفیف از سابقه خرید، قیمت Pricing و پیش‌نمایش Engagement ساخته می‌شوند.
- راهنمای تخفیف سبد از `IOrderingCartApi.GetCartDiscountSuggestionsAsync` می‌آید و برای همان سبد و شعبه در درخواست تکرار نمی‌شود.
- Checkout دستیار و موبایل علاوه بر مجوز دستیار، `customer-checkout:write` را هم می‌خواهد.
- جست‌وجوی Catalog پارامترهای `brandIds` و `vendorIds` را مطابق قرارداد Catalog می‌فرستد.
- کلید خریدپذیری شامل ProductId و تعداد پایه است.
- محدوده خرید یک‌بار از Customers ساخته و روی `AssistantRequestCache` نگه داشته می‌شود. خطای شعب یا مخاطب غیرقابل‌دسترس عملیات را متوقف می‌کند.
- `vendorIds` مدل با `AllowedVendorIds` همان فروشگاه قطع می‌شود. اگر هیچ شرکت مجازی نماند، Catalog بدون فیلتر صدا زده نمی‌شود.
- پیش‌نمایش تخفیف دسته‌های مشتری و فروشگاه را از محدوده کش‌شده می‌خواند.
- نشست ویزیتور با `delegated: isVisitorSession` همانند Pricing به شعب سفارش‌پذیر می‌رسد.
- زمان مرحله‌های محدوده، جست‌وجوی کالا، مشخصات کالا، قیمت، موجودی، پیش‌نمایش تخفیف، سبد، پیشنهاد سبد، Checkout، اجرای ابزار و پاسخ مدل ثبت می‌شود.
- get_credit_terms از IFinanceApi.GetCreditAccountAsync می‌خواند و خطای Finance به مانده صفر تبدیل نمی‌شود.
- پر کردن قفسه از پیشنهاد قبلی دوباره Catalog by-ids، قیمت و تخفیف تأییدشده را می‌خواند.

## ۵. فایل‌های اصلی
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Tools/AssistantToolConsent.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Tools/AssistantToolAccess.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Tools/AssistantToolRegistry.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Tools/AssistantCatalogSuggest.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Tools/AssistantCartPurchase.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Pricing/AssistantConfirmedPricing.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Pricing/AssistantPricingQueries.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Ordering/AssistantOrderingQueries.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Commerce/CustomerCommerceScope.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Commerce/CustomerCommerceScopeResolver.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Assistant/AssistantRequestCache.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/Assistant/AssistantTurnRunner.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/AssistantHttp.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/PreviewAssistantCheckout.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/ConfirmAssistantCheckout.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/Mobile/PreviewMobileCheckout.cs`
- `src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/Mobile/ConfirmMobileCheckout.cs`
- `src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/Assistant/AssistantCommerceParityRegressionTests.cs`
- `apps/customer/src/features/assistant/components/assistantProductSuggestions.tsx` در مخزن Frontend

## ۶. منطق تکراری حذف‌شده
محاسبه تخفیف مستقل hints و فهرست عمومی promotions از مسیر قطعی پیشنهاد تکرار حذف شد. هر دو ابزار پیشنهاد سبد از Ordering می‌خوانند. خواندن دوباره مخاطب تخفیف در همان درخواست حذف شد.

## ۷. فراخوانی غیرضروری
جست‌وجوی ساختگی «کالا» حذف شد. نتیجه پیشنهاد تخفیف همان سبد و شعبه در یک درخواست دوباره محاسبه نمی‌شود. جست‌وجوی Catalog برای شرکت پخش خارج از محدوده فروشگاه انجام نمی‌شود.

## ۸. سرویس‌های معتبر
Customers برای محدوده و شعب سفارش‌پذیر، Catalog برای کالا و VendorId و PackSize/PiecesPerCarton، Pricing برای قیمت شعبه مجاز، Engagement برای تخفیف تأییدشده، Ordering برای سبد و پیشنهاد و Checkout، Inventory برای کفایت موجودی همان شعبه، Finance برای کیف پول و اعتبار.

## ۹. قرارداد API
مجوز Checkout دستیار به `customer-checkout:write` اضافه شد. Schema ابزارهای جست‌وجو، پر کردن قفسه و راهنمای تخفیف فیلدهای واقعی Catalog و شعبه را دارد. بدنه HTTP ماژول‌های دیگر تغییر نکرد.

## ۱۰. دیتابیس
تغییری نیست.

## ۱۱. موارد باقی‌مانده
تست تطبیقی انتهابه‌انتها روی دیتابیس واقعی Customer و Assistant هنوز نوشته نشده است. سناریوهای تخفیف حجمی، جایزه و روش پرداخت همچنان از موتور Engagement موجود عبور می‌کنند و منطق موتور عوض نشده است. کارت دستیار هنوز مؤلفه `ProductCard` سایت را دوباره استفاده نمی‌کند؛ فیلدهای بسته‌بندی، قیمت پایه، مالیات و تخفیف احتمالی اضافه شده‌اند. هدف‌های p95 فقط با اندازه‌گیری روی داده واقعی قابل اعلام هستند. تست یکپارچگی ماژول‌های Catalog، Pricing، Inventory، Engagement، Ordering، Customers و FieldSales در این اجرا تکرار نشد. موجودی و فهرست کالای ویترین هنوز از HTTP همان قرارداد Customer خوانده می‌شود؛ IInventoryApi به ماژول Assistant وصل نشده است.

## ۱۲. ریسک انتشار و بازگشت
ریسک اصلی بستن ابزارها وقتی claim مجوز خالی است، و توقف نوبت وقتی خواندن شعب Customers شکست بخورد. بازگشت با برگرداندن فایل‌های Assistant و Frontend در همین فهرست انجام می‌شود. Migration برای بازگشت وجود ندارد.
