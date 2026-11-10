# گزارش آخرین وضعیت SalesAi

<div dir="rtl">

## محیط و نسخه

- Branch: `test-develop`
- Commit: `71b0aec1`
- API: `http://localhost:5000`
- محیط: QA/Development
- پایگاه‌داده: `OrderProDb` غیرProduction

## تست‌های خودکار

| لایه | نتیجه |
|---|---|
| Architecture | Pass |
| Contract | Pass |
| Integration | Pass |
| Unit | **Fail؛ 50 Pass و 1 Fail** |

تست شکست‌خورده: `PersonalizedOfferLifecycleTests.Apply_is_idempotency_safe_at_domain_boundary`

## تست QA واقعی

### ایجاد و Lifecycle Offer

- Create: HTTP 200
- Offer ID: `1ccbeecb-b50a-42a4-bc07-3794271b08c2`
- Customer، Store و Product معتبر بودند.
- Amount: `900,000`
- Accept: HTTP 204
- وضعیت بعد از Accept: `پذیرفته شده`

Approve برای این Offer با HTTP 400 رد شد، چون Approval آن از ابتدا `تأیید خودکار سیاست` بود.

### Apply Offer

دو درخواست Apply با دو Idempotency Key متفاوت ارسال شد:

- Apply اول: HTTP 204
- Apply دوم: HTTP 204
- وضعیت Offer: `اعمال شده در سبد`
- `appliedAtUtc` مقدار گرفت.
- دو Event از نوع `AppliedToCart` برای یک Offer ثبت شد.

### بررسی واقعی Cart

Cart مشتری بعد از Apply همچنان خالی بود:

```text
subtotalMinorUnits = 0
discountMinorUnits = 0
totalMinorUnits = 0
vendorBranches = []
```

بنابراین وضعیت Offer تغییر کرده، اما Business State واقعی Cart تغییر نکرده است.

### Visit Briefing

این Endpoint سالم است:

```text
GET /v1/sales-ai/briefings?page=1&pageSize=20 → HTTP 200
```

اما دادهٔ QA خالی است:

```text
items = []
totalCount = 0
```

### Offer منقضی و Quota

- تلاش برای ایجاد Offer با تاریخ انقضای گذشته: HTTP 400 با `SalesAi.Invalid`
- Apply Offer منقضی در مسیر واقعی اجرا نشد.
- Quota واقعی SalesAi و رقابت هم‌زمان هنوز تست نشده است.

## مشکلات اصلی

### ۱. اختلاف قرارداد Idempotency

تست انتظار دارد اجرای دوم Apply شکست بخورد، اما منطق فعلی اجرای دوم را موفق برمی‌گرداند.

باید مشخص شود:

- اجرای دوم باید موفق و بدون Event جدید باشد؛ یا
- اجرای دوم باید Conflict برگرداند.

در هر دو حالت رفتار Cart و Event Store باید قطعی و قابل تست باشد.

### ۲. ثبت موفقیت بدون تغییر واقعی Cart

Offer به `AppliedToCart` تغییر کرده، ولی Cart Line ایجاد نشده است.

Apply فقط زمانی موفق محسوب شود که این موارد تأیید شوند:

- Cart Line ایجاد شده باشد.
- Product و Quantity درست باشند.
- قیمت Offer در Cart ثبت شده باشد.
- Discount و Total درست باشند.
- Event فقط بعد از Commit واقعی Cart ثبت شود.

### ۳. Event تکراری

برای دو Apply متوالی دو Event `AppliedToCart` ثبت شد. باید Idempotency Event مشخص شود و Replay باعث Event تکراری نشود.

### ۴. Offer تا Order

این مسیر هنوز کامل اجرا نشده است:

```text
Create Offer
→ Accept
→ Apply
→ Cart
→ Checkout
→ Order
→ Invoice
```

### ۵. Briefing

Endpoint Briefing HTTP 200 می‌دهد، اما هیچ Briefing واقعی QA به Visit، Customer و Store متصل نیست.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت |
|---|---|
| ایجاد Offer | 🟡 Endpoint Pass؛ E2E کامل نیست |
| قبول Offer | 🟢 |
| Apply Offer | 🔴 Offer تغییر می‌کند ولی Cart تغییر نمی‌کند |
| Apply تکراری | 🔴 رفتار و تست ناسازگار؛ Event تکراری |
| Offer تا Cart | 🔴 Fail |
| Offer تا Order | ⚪ اجرا نشده |
| Offer منقضی | 🟡 Domain Test؛ Stage ناقص |
| Offer خارج Quota | ⚪ تست نشده |
| Visit Briefing | 🟡 Endpoint Pass، داده خالی |

## اقدامات لازم برای Cursor

1. قرارداد Idempotency را تعیین و تست Domain را با رفتار بیزینسی هماهنگ کن.
2. خطای Ordering/Cart را رفع کن.
3. Apply را اتمیک کن؛ تغییر Offer و Cart باید در وضعیت سازگار باشند.
4. Event `AppliedToCart` را idempotent کن.
5. تست Offer تا Cart، Checkout، Order و Invoice اضافه کن.
6. Offer منقضی و Offer خارج Quota را در QA بساز و اجرا کن.
7. Quota را با دو Customer به‌صورت هم‌زمان تست کن.
8. یک Visit و Briefing واقعی QA ایجاد و خواندن آن را تست کن.
9. پس از اصلاح، تمام تست‌های SalesAi و Regression Ordering را اجرا کن.

وضعیت کلی SalesAi فعلاً **NOT READY** است.

</div>
