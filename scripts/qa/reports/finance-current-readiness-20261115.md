<div dir="rtl" align="right">

# گزارش اجرای تازه Finance و Payment

تاریخ اجرا: `2026-11-15`  
محیط: Local/QA و دیتابیس غیرProduction `OrderProDb`  
Branch: `develop-test`  
Commit: `2faa944d`  
تغییر کد Production: انجام نشد

## نتیجه تست‌های خودکار

| لایه | نتیجه |
|---|---:|
| Unit | ۱۲۷ Pass، صفر Fail |
| Contract | ۹ Pass، صفر Fail |
| Integration | ۷ Pass، صفر Fail |
| Architecture | ۲۷ Pass، صفر Fail |
| مجموع | **۱۷۰ Pass، صفر Fail** |

## داده QA استفاده‌شده

| موجودیت | شناسه |
|---|---|
| Invoice | `3d708b4b-4d40-4e9d-86b0-4cea531bde00` |
| Order | `772f2a50-b125-4120-a439-7f0fd2586662` |
| Customer | `0653a2a2-321d-4b70-ad1a-f58fada0016c` |
| Payment | `42777a1a-725e-410e-878f-df7379bde24f` |
| Partial Reversal | `42b1c92e-6268-4117-819f-b443bdcb2df8` |
| Final Reversal | `15d48736-3c3e-4e1a-9b98-2100e7c218fd` |
| Reconciliation Run | `b2242cf4-cb31-4443-a9ef-1123e8f1550b` |

## نتایج API و دیتابیس

| سناریو | نتیجه | مدرک |
|---|---|---|
| ثبت Payment | Pass | HTTP 201؛ مبلغ ۱۰۰۰، وضعیت Invoice=`partial` |
| اجرای تکراری Payment | Pass | همان Payment و `replayed=true`؛ رکورد دوم ساخته نشد |
| همان Idempotency Key با مبلغ متفاوت | Pass | HTTP 409، `Invoices.IdempotencyConflict` |
| مبلغ صفر | Pass | HTTP 400، `GreaterThanValidator` |
| مبلغ بیشتر از مانده Invoice | Pass | HTTP 400، `Invoices.InvalidPayment` |
| Refund جزئی | Pass | HTTP 201؛ مبلغ ۴۰۰ و وضعیت `partially_refunded` |
| Refund تکمیلی/کامل | Pass | HTTP 201؛ مبلغ ۶۰۰ و وضعیت `refunded` |
| Invoice پس از Refund کامل | Pass | `paidMinorUnits=0` و `status=refunded` |
| Payment Ledger | Pass | یک Payment و دقیقاً دو Reversal با Parent صحیح ثبت شد |
| Reconciliation جاری | Pass | HTTP 200؛ ۹ Account، ۵ Wallet و ۴۷ Invoice؛ `issues=[]` |
| ثبت Reconciliation Run | Pass | HTTP 200؛ `issueCount=0` |
| فراخوانی Payment بدون Token | Pass امنیتی | HTTP 401 |

## Callback واقعی درگاه

Callback صرفاً به علت نبود Credential اجرا نشده نیست؛ در نسخه فعلی ماژول Finance موارد زیر اصلاً وجود ندارند:

- Endpoint ورودی Payment Callback/Webhook؛
- قرارداد Payload رسمی Provider؛
- اعتبارسنجی Signature/HMAC؛
- Client یا Adapter درگاه پرداخت؛
- نگهداری Provider Transaction ID و Callback status؛
- عملیات Verify/Inquiry با Provider؛
- Retry و Timeout ارتباط با Provider.

جست‌وجوی تمام Endpointهای پروژه نشان داد Callback موجود فقط مربوط به `MarketingIntel` است و Finance هیچ Payment Callback Endpoint ندارد. Endpoint فعلی:

`POST /v1/finance/invoices/{invoiceId}/payments`

یک عملیات داخلی احرازشده با Permission `payments-write` است و Callback عمومی/امضاشده درگاه نیست. فراخوانی بدون Token نیز HTTP 401 می‌دهد.

## معنی Refund فعلی

Refund فعلی در واقع یک `Reversal` داخلی در Payment Ledger است و محاسبات Invoice را درست اصلاح می‌کند؛ اما هیچ درخواست Refund به یک Payment Gateway واقعی ارسال نمی‌شود. بنابراین:

- Accounting Refund داخلی: سبز
- Refund واقعی پول در درگاه: پیاده‌سازی/اثبات نشده

## معنی Reconciliation فعلی

Reconciliation فعلی سازگاری داده‌های داخلی Account، Wallet، Invoice و Ledger را بررسی می‌کند و در اجرای تازه بدون مغایرت بود. اما Settlement یا Transaction Report واقعی درگاه را دریافت و با Ledger داخلی مقایسه نمی‌کند. بنابراین:

- Internal Reconciliation: سبز
- Gateway Settlement Reconciliation: پیاده‌سازی/اثبات نشده

## تغییرهای Production موردنیاز

1. تعریف `IPaymentGateway` و Adapter درگاه منتخب.
2. Endpoint آغاز پرداخت و تولید Provider Reference/Redirect.
3. Endpoint Callback اختصاصی Provider.
4. اعتبارسنجی Signature، Merchant، Currency، Amount، Invoice و Transaction ID.
5. Verify/Inquiry سمت سرور قبل از موفق اعلام‌کردن Payment.
6. Idempotency بر اساس Provider Transaction ID و Event ID.
7. رد Callback تکراری با مبلغ یا Invoice متفاوت بدون تغییر وضعیت قبلی.
8. ثبت وضعیت‌های `Pending`, `Succeeded`, `Failed`, `TimedOut`, `RefundPending`, `Refunded`.
9. Timeout، Retry محدود، Backoff و Circuit Breaker.
10. Refund واقعی Provider و ثبت نتیجه فقط پس از تأیید Provider.
11. دریافت Settlement/Transaction Report و Reconciliation با داده درگاه.
12. Audit و Trace کامل بدون ثبت Secret یا اطلاعات حساس.
13. تست Integration و E2E برای Callback معتبر، تکراری، Signature نامعتبر، مبلغ متفاوت، Timeout و Refund واقعی.

## وضعیت نهایی

| بخش | وضعیت |
|---|---|
| منطق داخلی Finance | سبز |
| Idempotency داخلی | سبز |
| Refund/Reversal حسابداری | سبز |
| Reconciliation داخلی | سبز |
| اتصال Payment Gateway | قرمز؛ وجود ندارد |
| Callback واقعی | قرمز؛ Endpoint وجود ندارد |
| Refund واقعی Provider | قرمز؛ وجود ندارد |
| Reconciliation با Settlement درگاه | قرمز؛ وجود ندارد |

وضعیت کلی Finance برای استفاده صرفاً داخلی: `READY`  
وضعیت کلی Finance برای پرداخت اینترنتی واقعی: `NOT READY`

</div>
