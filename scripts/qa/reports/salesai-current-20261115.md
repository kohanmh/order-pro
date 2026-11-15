<div dir="rtl">

# گزارش بررسی فعلی SalesAi؛ Offer تا Cart و Order

تاریخ اجرا: 2026-11-15

- Branch: `develop-test`
- Commit: `2faa944d`
- محیط: Local/QA
- دیتابیس: `OrderProDb` غیرProduction
- تغییر کد Production: انجام نشد

## نتیجه کلی

وضعیت SalesAi: **🔴 NOT READY برای اعمال قیمت Offer**

مسیر Create Offer → Apply → Cart → Checkout → Order → Invoice واقعاً اجرا شد. ایجاد و Lifecycle Offer کار می‌کند و سفارش نیز ساخته می‌شود، اما مبلغ Offer به Cart، Order و Invoice منتقل نمی‌شود. Idempotency اجرای مجدد Apply نیز صحیح نیست.

## تست‌های خودکار

| لایه | نتیجه |
| --- | ---: |
| Unit | 51 Pass، 0 Fail |
| Integration | 2 Pass، 0 Fail |
| Contract | 2 Pass، 0 Fail |
| Architecture | 2 Pass، 0 Fail |
| مجموع | **57 Pass، 0 Fail** |

## داده و مسیر E2E

| موجودیت | شناسه / مقدار |
| --- | --- |
| Offer | `44ca6be1-7947-4f54-a78a-b8e77b318019` |
| Customer | `d0d26ae7-81b4-418b-a457-7ba7d75b3bd7` |
| Store | `ce99e03d-18af-4962-984d-152e8973bb26` |
| Product | `1543de9e-2e29-4726-939c-87d152483b97` |
| مبلغ Offer | 700000 IRR |
| مقدار پیشنهادی | 1 |
| وضعیت تأیید | AutoApproved |
| Cart | `a7f3e4e2-1be0-4395-a14e-0835a8e9a4b1` |
| Order | `a99e1760-a3cc-4774-9df6-3f1143bf6dc6` |
| Invoice | `5933c114-fcd1-4744-9f87-4cf2b5cb15a3` |

## نتیجه گام‌ها

| گام | HTTP / وضعیت | نتیجه |
| --- | --- | --- |
| دسترسی Customer و Store | HTTP 200 | Pass |
| Create Offer | HTTP 200 | Pass |
| Apply Offer | HTTP 204 | Pass فنی |
| ثبت Event Proposed | ثبت شد | Pass |
| ثبت Event Accepted | ثبت شد | Pass |
| ثبت Event AppliedToCart | ثبت شد | Pass |
| ایجاد Cart Line | ایجاد شد | Pass |
| Checkout Preview | HTTP 200 | Pass |
| Checkout | HTTP 200 | Pass |
| وضعیت Order | Approved | Pass |
| صدور Invoice | Issued / Unpaid | Pass |
| اعمال مبلغ Offer | 700000 انتظار، 900000 واقعی | **Fail** |
| Apply تکراری با همان Idempotency Key | HTTP 400 `SalesAi.CartApplyFailed` | **Fail** |

## تطبیق مبلغ

| مرحله | مبلغ واقعی |
| --- | ---: |
| SalesAi Offer Amount | 700000 |
| Cart Payable | 900000 |
| Checkout Preview | 900000 |
| Order Total | 900000 |
| Invoice Total | 900000 |

Cart، Checkout، Order و Invoice با یکدیگر سازگارند، اما همگی قیمت عادی Pricing/Engagement را استفاده کرده‌اند و مبلغ SalesAi Offer را نادیده گرفته‌اند.

## علت فنی قطعی

`ApplyOfferToCartCommandHandler` فقط ProductId و Quantity را به `ISalesCartClient` می‌فرستد. `SalesCartClient` نیز فقط درخواست عمومی `ordering/carts/add-products` را با ProductId و Quantity ارسال می‌کند. هیچ‌یک از موارد زیر به Ordering منتقل نمی‌شوند:

- OfferId
- Offer Amount
- DiscountPercent مربوط به Offer
- PricingReference یا PricingSource مربوط به SalesAi
- امضای قیمت یا Price Snapshot

بنابراین Ordering قیمت محصول را مجدداً از Pricing/Engagement Resolve می‌کند و مبلغ 900000 را برمی‌گرداند.

## مشکل Idempotency

اجرای دوم Apply با همان کلید باید Replay موفق و بدون تغییر اضافه باشد، اما HTTP 400 با `SalesAi.CartApplyFailed` برمی‌گردد. علت این است که پاسخ Replay از Ordering، خط جدیدی در `Added` ندارد و `SalesCartClient` فقط `Added.Count > 0` را موفق می‌داند. در نتیجه Replay معتبر به‌اشتباه Failure تفسیر می‌شود.

در اجرای اول فقط یک Event از نوع `AppliedToCart` ثبت شد و اجرای شکست‌خورده Event دوم ایجاد نکرد؛ این بخش سالم است.

## نقص Timestamp

Offer به وضعیت Applied رسید و Event Accepted ثبت شد، اما `AcceptedAtUtc` مقدار نگرفت. متد Domain مربوط به Accept زمان جاری را دریافت و ذخیره نمی‌کند. برای Audit کامل Lifecycle باید این Timestamp ثبت شود.

## کار لازم برای Cursor

### ۱. قرارداد قیمت Offer

یک قرارداد صریح میان SalesAi، Pricing و Ordering تعریف شود. Apply باید حداقل این اطلاعات را منتقل کند:

- OfferId
- CustomerId و StoreId
- ProductId و Quantity
- Offer Unit Price یا Discount
- تاریخ انقضا
- Price Snapshot/Signature معتبر
- Idempotency Key

Ordering نباید قیمت ارسالی Client را بدون اعتبارسنجی بپذیرد. قیمت Offer باید Server-side از SalesAi/Pricing Resolve و اعتبارسنجی شود.

### ۲. ثبت Price Source

در CartItem، OrderLine و InvoiceLine باید منبع قیمت ثبت شود، مانند:

```text
PricingSource = SalesAiOffer
PricingReference = OfferId
```

### ۳. Idempotency Replay

`SalesCartClient` باید پاسخ Replay موفق را نیز Success بداند؛ برای مثال:

- `Added.Count > 0` یا
- `Replayed == true` همراه CartId معتبر و بدون Skipped/Conflict.

اجرای مجدد نباید Quantity را دوباره افزایش دهد و نباید Event تکراری بسازد.

### ۴. انقضا، وضعیت و Scope

پیش از Apply باید Server-side بررسی شود:

- Offer منقضی نشده باشد.
- Status یکی از Proposed/Presented/Accepted مجاز باشد.
- ApprovalStatus مجاز باشد.
- Customer، Store، User/Tenant و Product دقیقاً تطبیق داشته باشند.
- Offer ردشده یا Expired قابل Apply نباشد.

### ۵. Lifecycle Audit

`AcceptedAtUtc` هنگام Accept خودکار یا صریح ثبت شود. Timestampهای Proposed، Presented، Accepted، Applied، Rejected و Expired باید قابل Audit باشند.

### ۶. تست‌های لازم پس از اصلاح

1. Offer 700000 روی محصول 1000000 باید Cart Payable را مطابق 700000 ثبت کند.
2. Cart، Checkout، Order و Invoice باید همگی همان قیمت Offer را داشته باشند.
3. Apply تکراری با همان Key باید Replay موفق باشد و Quantity/Event تکراری نسازد.
4. Apply با Key متفاوت روی Offer Applied باید طبق قرارداد مشخص Conflict یا Success بدون Mutation بدهد.
5. Offer منقضی، Rejected، خارج از Quota و متعلق به Customer/Store دیگر باید رد شود.
6. Race دو Apply هم‌زمان فقط یک Cart Mutation و یک AppliedToCart Event ایجاد کند.
7. Refund/Return باید PricingReference مربوط به Offer را حفظ کند.

## معیار سبزشدن

SalesAi فقط زمانی سبز کامل است که مبلغ Offer در Cart، Checkout، Order و Invoice یکسان باشد؛ Apply تکراری Idempotent باشد؛ وضعیت‌ها و Expiry/Scope کنترل شوند؛ و تمام تست‌های بالا Pass شوند.

</div>
