# ممیزی وابستگی‌های QuantityUnit

تاریخ: ۲۰۲۶-۱۲-۲۹

ریشه Backend: `OrderPro.Service`  
ریشه Frontend: `Frontend`  
نسخه اولیه Backend: شاخه `develop`، `e716b5b1`  
نسخه اولیه Frontend: شاخه `develop`، `0d65643a1`

## علت خطای Stage

`GET /v1/ordering/carts/{cartId}/discount-suggestions` از مسیر `GetAmazingProductCandidatesQuery` و `AmazingProductCandidateLoader` طرح‌ها را با Dapper می‌خواند. ستون `engagement.Discounts.QuantityUnit` به `DiscountQuantityUnit` نگاشت می‌شد. مقدار رشته خالی باعث این خطا می‌شد:

`System.Data.DataException: Error parsing column 4 (QuantityUnit= - String)`

سپس `System.ArgumentException: Must specify valid information for parsing in the string.`

همین خطا روی SQL Server آزمایشی مستقل بازتولید شد.

## شمارش اولیه

روی HEAD اولیه:

- Backend: ۲۰۲ خط حاوی `QuantityUnit`
- Frontend: ۶۴ خط حاوی `quantityUnit`

## دسته‌بندی استفاده‌های اولیه

| Module | File | Class | Current Usage | Discount Type | Business Purpose | Required Change | Risk | Test Coverage |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Engagement | `AmazingProductCandidateLoader.cs` | `DiscountRow` | خواندن `d.QuantityUnit` به Enum | Volume و پیشنهاد کالا | واحد سرآیند قدیمی | حذف ستون از SELECT و مدل | خطای ۵۰۰ | `VolumeQuantityUnitDropSqlTests` |
| Engagement | `Discount.cs` | `Discount` | فیلد دامنه سرآیند | همه انواع | واحد قدیمی حجمی | حذف از دامنه | محاسبه اشتباه | تست‌های دامنه و موتور |
| Engagement | `DiscountSchemeLoader.cs` | loader | ستون SQL و Rehydrate | Volume | بارگذاری طرح | حذف ستون | شکست نقل‌قول | تست SQL پله مستقل |
| Engagement | `CreateDiscount` / `UpdateDiscount` | command/validator | پیش‌فرض `Piece` برای مقدار خالی | Volume | ثبت طرح | حذف فیلد و پیش‌فرض ساختگی | معنای اشتباه طرح | تست قرارداد و اعتبارسنجی |
| Engagement | `GetAdminDiscount*` | response | برگشت واحد سرآیند | Admin | نمایش فرم | حذف از قرارداد | فرم منسوخ | تست نگاشت Admin |
| Engagement | `PromotionStatusEvaluator.cs` | status | واحد سرآیند در پاسخ موبایل | Volume | پیشرفت طرح | حذف و اتکا به مبنای پله | نمایش واحد مشترک | تست وضعیت موبایل |
| Engagement | `DiscountEnums.cs` | `DiscountQuantityUnit` | Enum نمایشی از مبنای پله | Volume | برچسب Piece/Carton/Rial | حفظ؛ دیگر از سرآیند خوانده نشود | کم | `DiscountEngineTests` |
| Engagement | `DiscountEngine.cs` | engine | نگاشت `CalculationBasis` به واحد نمایش | Volume | خروجی موتور | حفظ | کم | تست موتور |
| Engagement | `GetAmazingProductCandidatesQueryHandler.cs` | mapper | فیلتر پله با واحد نگاشت‌شده از مبنا | Volume | گروه‌بندی پیشنهاد عدد/کارتن/ریال | حفظ؛ منبع پله است | کم | تست Amazing |
| Engagement | `DiscountTier.cs` | create | `InvalidQuantityUnit` برای مبنای نامعتبر | Volume | اعتبارسنجی پله | حفظ پیام خطا | کم | تست پله |
| Assistant | `AssistantCartQuantity.cs` | `AssistantQuantityUnit` | واحد بسته‌بندی سبد | نامرتبط | تبدیل کارتن/بسته به عدد | حفظ | کم | تست دستیار |
| Engagement | Migration تاریخی `20261120135529_Create Database.cs` | schema اولیه | ایجاد ستون | تاریخی | تاریخچه | حفظ | کم | تست ارتقا |
| Frontend Admin | فرم و schema | `quantityUnit` سرآیند | فیلد اجباری قدیمی | Volume | ثبت طرح | حذف از schema و ارسال | ذخیره نامعتبر | تست قرارداد فرم |
| Frontend Customer | `promotionStatus.ts` | parser | خواندن واحد سرآیند | Volume | نمایش پیشرفت | حذف؛ مبنا از پله | نمایش اشتباه | typecheck |

## تصمیم نهایی QuantityUnit سرآیند

بررسی سورس نشان داد هیچ نوع تخفیف دیگری برای محاسبه به `Discount.QuantityUnit` وابسته نیست. واحد شرط فقط از `DiscountTier.CalculationBasis` می‌آید. بنابراین ستون، فیلد دامنه، قرارداد API و فرم Admin حذف شدند.

`DiscountQuantityUnit` به‌عنوان Enum نمایشی مشتق از مبنای پله باقی ماند و دیگر فیلد سرآیند نیست.

## ستون‌های سرآیند بررسی‌شده و حفظ‌شده

- `MinimumQuantity`: محدودیت عمومی بعضی طرح‌های غیرحجمی و قرارداد Admin
- `ValueKind` / `Value`: تخفیف محصول، سبد، پرداخت و ترکیبی
- `MaximumDiscountAmount`: سقف مبلغ طرح
- `DiscountProducts`: کالاهای طرح غیرحجمی؛ پله حجمی از `DiscountTierProducts` خوانده می‌شود

هیچ‌کدام فقط به‌خاطر تشابه نام با فیلد پله حذف نشدند.
