# گزارش آخرین وضعیت Engagement و MarketingIntel

<div dir="rtl">

## محیط و نسخه

- Branch: `test-develop`
- Commit: `71b0aec1`
- API: `http://localhost:5000`
- محیط: QA/Development
- پایگاه‌داده: `OrderProDb` غیرProduction
- داده‌های ایجادشده/تغییریافته فقط QA هستند.

## تست‌های خودکار

| ماژول | Architecture | Contract | Integration | Unit | نتیجه |
|---|---:|---:|---:|---:|---|
| Engagement | Pass | Pass | Pass | Pass | 4 پروژه، صفر Fail |
| MarketingIntel | Pass | Pass | Pass | Pass | 4 پروژه، صفر Fail |

## نتایج Stage/QA

| سناریو | نتیجه |
|---|---|
| Engagement capabilities | HTTP 200، Pass |
| MarketingIntel dashboard | HTTP 200، Pass |
| Campaign خواندن | HTTP 200، Pass |
| Campaign Submit | HTTP 204، Pass |
| Campaign Approve | HTTP 204، Pass |
| Campaign Launch | HTTP 204، Pass |
| Campaign Running | Pass |
| Segment Preview | HTTP 200، تعداد 10، Pass |
| Segment Materialize | HTTP 200، تعداد 10، Pass |
| افزودن Member به Segment | HTTP 200، Pass |
| Journey Start | HTTP 200، Pass |
| Journey Advance | HTTP 204، Pass |
| Journey Complete | HTTP 204، Pass |
| Promotion Quote معتبر | HTTP 200، eligible=true، Pass |
| Discount Validate | HTTP 200، valid=true، Pass |
| Discount Quote | HTTP 200، تخفیف 100,000، Pass |
| Promotion Reserve/Release | HTTP 200، Reserved و Released، Pass |
| Promotion منقضی | HTTP 200، eligible=false، Pass |
| Quota هم‌زمان دو Customer | یکی HTTP 200 و دیگری HTTP 400، Pass |
| Campaign execution processing | HTTP 200، 11 execution پردازش شد |
| Campaign assignment records | HTTP 200، Pass |
| Delivery records | HTTP 200، وضعیت Queued مشاهده شد |

## جزئیات مهم

### Campaign و Trigger

Campaign QA از وضعیت Draft عبور کرد:

```text
Draft → Submitted → Approved → Running
```

سپس پردازش Execution اجرا شد:

```text
processed = 11
```

در Executionها وضعیت‌های زیر دیده شد:

- `Sent`
- `Skipped:no_consent`

بنابراین Trigger و Assignment در محیط داخلی QA اجرا شده‌اند؛ اما تحویل نهایی Provider هنوز اثبات نشده است.

### Segment

- Preview: تعداد 10 مخاطب
- Materialize: اضافه‌شدن 10 عضو
- Add Member مستقل: موفق
- فهرست اعضا و دادهٔ Segment قابل خواندن است.

### Journey

یک Journey Run واقعی ساخته شد:

- Start: HTTP 200
- Advance: HTTP 204
- Complete: HTTP 204

وضعیت Journey از `Active` به حالت تکمیل‌شده منتقل شد.

### Promotion و Discount

Promotion معتبر:

```text
Code: QA-20261110043426-PROMO
Subtotal: 1,000,000
Discount: 100,000
Eligible: true
```

Discount معتبر:

```text
Code: QA-20261110043426-DISCOUNT
Subtotal: 1,000,000
Discount: 100,000
Total: 900,000
```

Promotion منقضی‌شده نیز درست رد شد:

```text
eligible = false
reason = not_eligible_or_capacity_unavailable
```

### Quota هم‌زمان

دو Customer به‌صورت هم‌زمان برای Promotion با `usageLimit=1` درخواست Reserve ارسال کردند:

- Customer اول: HTTP 200، `state=Reserved`
- Customer دوم: HTTP 400، `Promotions.NotEligible`
- Reservation اول بعداً با موفقیت Release شد.

این سناریو در QA سبز است.

## موارد هنوز ناقص یا Blocked

### ۱. اعمال Discount روی Cart و Checkout

محاسبهٔ Discount در Endpoint مستقل موفق است، اما مسیر واقعی Cart/Checkout به خطای Ordering در افزودن Product فعال وابسته است:

```text
POST /v1/ordering/carts/{cartId}/items
HTTP 500
```

پس هنوز تطبیق کامل این زنجیره اثبات نشده است:

```text
Promotion/Discount → Cart → Checkout → Order → Invoice
```

### ۲. اثر Discount روی Invoice

Invoice معتبر از مسیر کامل Checkout ایجاد نشده است؛ بنابراین مقدار Discount روی Invoice هنوز Stage-verified نیست.

### ۳. Push Provider واقعی

Campaign و Execution داخلی اجرا شدند و وضعیت‌های `Sent` و `Queued` مشاهده شد، اما این موارد هنوز اثبات نشده‌اند:

- تحویل واقعی به Push Provider
- دریافت Delivery Callback معتبر
- وضعیت Delivered در Provider واقعی
- Retry و Failure Provider

Callback بدون کلید داخلی با HTTP 401 رد شد و با کلید QA برای شناسهٔ ناشناخته HTTP 404 برگشت؛ بنابراین Provider باید یک ExternalId معتبر برای تست Callback فراهم کند.

### ۴. Consent

بخشی از Executionها با وضعیت زیر رد شدند:

```text
Skipped:no_consent
```

این رفتار از نظر جلوگیری از ارسال بدون رضایت درست است، اما برای اثبات ارسال Push باید Customer دارای Consent معتبر و Device Token فعال باشد.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت |
|---|---|
| Campaign | 🟢 در QA اجرا شد |
| Segment | 🟢 در QA اجرا شد |
| Journey | 🟢 در QA اجرا شد |
| Trigger | 🟢 داخلی؛ Provider واقعی باقی است |
| Promotion | 🟢 Quote/Reserve/Release موفق |
| Discount درصدی | 🟢 |
| Discount مبلغی | 🟢 تست خودکار؛ Stage مستقل مبلغی تکمیل شود |
| Quota | 🟢 Race هم‌زمان Pass |
| Expiry | 🟢 Promotion منقضی رد شد |
| پیشنهاد شخصی‌سازی‌شده تا Order | 🟡 تا Cart/Order کامل نیست |
| Discount روی Cart | 🟡 وابسته به خطای Ordering |
| Discount روی Checkout | 🟡 مسیر کامل اجرا نشده |
| Discount روی Invoice | ⚪ Invoice واقعی موجود نیست |
| Promotion به Notification | 🟡 Execution داخلی/Queued؛ Provider واقعی ناقص |
| Push Campaign | 🟡 Campaign/Execution Pass؛ Delivered واقعی ناقص |

## نتیجهٔ نهایی

هستهٔ Engagement و MarketingIntel و اکثر سناریوهای داخلی QA سبز هستند، اما وضعیت کلی هنوز **NOT READY** است؛ چون Cart/Checkout/Invoice و Push Provider واقعی تا انتها اثبات نشده‌اند.

</div>
