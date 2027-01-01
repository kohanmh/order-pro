<div dir="rtl" lang="fa">

# معماری نهایی تخفیف پلکانی

## نام و شناسه

نام نمایشی در همه رابط‌ها: **تخفیف پلکانی**.

شناسه فنی Backend بدون تغییر باقی می‌ماند: `DiscountCategory.Volume`.

مدل مستقل `DiscountCategory.Combo` پس از انتقال داده، پوشش رفتاری و تست برابری از مسیر اجرایی حذف می‌شود. مقدار قدیمی Combo به مدل دیگری اختصاص داده نمی‌شود. چون `Category` در دیتابیس به‌صورت رشته ذخیره می‌شود، حذف مصرف اجرایی Combo مقدار عددی سایر Enumها را تغییر نمی‌دهد.

نام `Volume` در Namespaceها و کلاس‌های موجود حفظ می‌شود.

## ساختار طرح

```text
Discount
    ├── General Conditions
    ├── Audience
    ├── Vendor Scope
    ├── Priority
    ├── Usage Limits
    └── DiscountTiers
            ├── TierOrder
            ├── Quantity Range
            ├── Carton Range
            ├── Amount Range
            ├── Distinct Product Range
            ├── RewardKind
            ├── RewardScope
            ├── DiscountTierProducts
            │       ├── ProductId
            │       ├── MinQuantity
            │       ├── MaxQuantity
            │       └── IsRequired
            └── GiftOptions
                    └── GiftItems
```

کالاهای هدر طرح منبع تعیین کالاهای مشمول پله نیستند. هر پله مجموعه کالای مستقل دارد. یک کالا می‌تواند در چند پله همان طرح با شرایط متفاوت باشد. تکرار `ProductId` در یک پله ممنوع است.

## چهار شرط مستقل پله

1. مجموع تعداد قوطی
2. مجموع تعداد کارتن
3. مجموع مبلغ ریالی
4. تعداد کالاهای متمایز واجد شرایط

برای هر شرط حداقل و حداکثر مستقل وجود دارد. انتخاب‌گر مبنای محاسبه وجود ندارد. همه شروط مقداردهی‌شده با AND ارزیابی می‌شوند.

## محدوده پاداش

```csharp
public enum VolumeRewardScope : byte
{
    QualifiedProducts = 0,
    AllPresentTierProducts = 1
}
```

پیش‌فرض: `QualifiedProducts`.

`RewardScope` فقط مجموعه خطوط پاداش را تعیین می‌کند و محاسبه شرط پله را تغییر نمی‌دهد.

## موتور محاسبه

SQL فقط کاندیداها را محدود و داده‌های لازم را گروهی می‌خواند. نتیجه احراز و پاداش فقط در Domain محاسبه می‌شود.

کلاس‌های محاسبه در `Domain/Discounts/Calculations`:

- `TierProductConditionEvaluator`
- `TierPurchaseMetricsCalculator`
- `TierRangeEvaluator`
- `VolumeTierEligibilityEvaluator`
- `VolumeTierSelector`
- `TierRewardCalculator`

کلاس موازی با مسئولیت تکراری ساخته نمی‌شود. کلاس‌های فعلی معادل Refactor می‌شوند.

## انتخاب پله

برای هر طرح و محدوده مجاز فقط یک پله انتخاب می‌شود:

```text
Winner = EligibleTiers.OrderByDescending(TierOrder).FirstOrDefault()
```

اگر پله بالاتر از نظر خرید احراز شده ولی جایزه‌اش ناموجود باشد، سیستم به پله پایین‌تر برنمی‌گردد.

## حداقل مبلغ عمومی سبد

`MinimumCartAmount` هدر طرح با `MinAmount` پله متفاوت است. مقدار صفر هدر یعنی نبود شرط عمومی. طرح پلکانی دیگر از این کنترل عمومی مستثنا نیست.

## نمودار موجودیت

```mermaid
erDiagram
    Discounts ||--o{ DiscountTiers : has
    DiscountTiers ||--o{ DiscountTierProducts : contains
    DiscountTiers ||--o{ DiscountTierGiftOptions : offers
    DiscountTierGiftOptions ||--o{ DiscountTierGiftOptionItems : includes
    Discounts {
        uniqueidentifier Id
        nvarchar Category
        decimal MinimumCartAmount
        decimal MaximumDiscountAmount
    }
    DiscountTiers {
        uniqueidentifier Id
        uniqueidentifier DiscountId
        int TierOrder
        int MinQuantity
        int MaxQuantity
        decimal MinCartons
        decimal MaxCartons
        bigint MinAmount
        bigint MaxAmount
        int MinDistinctProducts
        int MaxDistinctProducts
        nvarchar RewardKind
        tinyint RewardScope
    }
    DiscountTierProducts {
        uniqueidentifier Id
        uniqueidentifier DiscountTierId
        uniqueidentifier ProductId
        int MinQuantity
        int MaxQuantity
        bit IsRequired
    }
```

## جریان ایجاد و ویرایش طرح

```mermaid
flowchart TD
    A[ورود ادمین] --> B[اعتبارسنجی هدر و مخاطب]
    B --> C[اعتبارسنجی هر پله و کالا]
    C --> D{شرایط معتبر است؟}
    D -- خیر --> E[خطای فارسی کنار فیلد]
    D -- بله --> F[ذخیره طرح و پله‌ها]
    F --> G[خواندن جزئیات از قرارداد واحد]
```

</div>
