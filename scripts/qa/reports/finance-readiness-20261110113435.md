# Finance و Payment — گزارش آمادگی QA

## دامنه و نسخه

- Repository: `D:\Projects\fullorderpro\OrderPro`
- Branch: `test-develop`
- Commit: `e8151b68`
- API: `http://localhost:5000`
- Database: `OrderProDb` (محیط غیرProduction)
- زمان بررسی: `2026-11-10`
- تغییر Production: انجام نشد

## خلاصه اجرایی

وضعیت کلی Finance: **🟡 نیمه‌آماده / NOT READY برای اعلام سبز کامل**

منطق داخلی، APIهای QA، پرداخت Sandbox، idempotency، اعتبار، Refund و تطبیق حساب‌ها شواهد اجرایی موفق دارند. با این حال Callback واقعی درگاه و مسیر شکست واقعی Provider هنوز با Credential و Endpoint واقعی اجرا نشده‌اند؛ بنابراین وضعیت کلی هنوز سبز کامل نیست.

## نتایج تست خودکار

تست‌ها با اجرای مستقیم DLLهای Test Runner اجرا شدند؛ این روش در این repository معتبر است، چون اجرای عمومی `dotnet test` برای پروژه‌های xUnit v3/Microsoft Testing Platform در برخی پروژه‌ها `Zero tests ran` و Exit Code 5 گزارش می‌کند.

| لایه | Pass | Fail | Error | Skip |
|---|---:|---:|---:|---:|
| Unit | 127 | 0 | 0 | 0 |
| Contract | 9 | 0 | 0 | 0 |
| Integration | 7 | 0 | 0 | 0 |
| Architecture | 27 | 0 | 0 | 0 |
| **جمع** | **170** | **0** | **0** | **0** |

## نتایج Stage/QA

| سناریو | نتیجه | مدرک |
|---|---|---|
| ایجاد Payment در Sandbox محلی | **Pass** | `POST /v1/finance/invoices/{invoiceId}/payments` با Payment جدید و مبلغ 1000 |
| اجرای تکراری با همان Idempotency Key | **Pass** | پاسخ دوم بدون ایجاد Payment تکراری برگشت |
| همان Idempotency Key با مبلغ متفاوت | **Pass** | HTTP `409 Conflict` |
| Credit Reservation و Release | **Pass** | رزرو QA ایجاد و با endpoint release آزاد شد؛ Ledger ثبت شد |
| لیست Payment/Credit Account/Credit Ledger/Credit Reservation | **Pass** | همه endpointهای Admin با HTTP `200` پاسخ دادند |
| Refund جزئی | **Pass** | Refund مبلغ 400 با HTTP `201` و وضعیت `partially_refunded` |
| Refund کامل پس از Refund جزئی | **Pass** | Refund مبلغ 600 با HTTP `201` و وضعیت `refunded` |
| Reconciliation جاری | **Pass** | `accountsChecked=5`, `walletsChecked=4`, `invoicesChecked=36`, `issues=[]` |
| اجرای Reconciliation Run | **Pass** | `issueCount=0` و ثبت Run با HTTP `200` |
| پرداخت با مبلغ صفر/منفی | **Pass (validation)** | HTTP `400`, کد `GreaterThanValidator` |
| پرداخت بیشتر از مانده Invoice | **Pass (validation)** | HTTP `400`, کد `Invoices.InvalidPayment` |
| Callback واقعی Gateway و Callback تکراری | **Blocked** | `ORDERPRO_E2E_PAYMENT_CALLBACK_URL` و `ORDERPRO_E2E_PAYMENT_CALLBACK_JSON` تنظیم نشده‌اند |
| Payment ناموفق از Provider واقعی | **Unproven/Blocked** | Sandbox فعلی فقط ثبت Payment محلی را اثبات می‌کند؛ Provider failure واقعی Credential/Endpoint لازم دارد |

## داده‌های QA استفاده‌شده

- Invoice: `485f296a-c1fa-46ec-8092-399132d7e655`
- Customer: `6babb1d8-aa85-4766-9990-2239d9ee6fee`
- Order: `548b3dc2-da0a-4f0b-a854-5be0a27407c7`
- Payment آزمایشی: `d91a3ff0-88ed-4dcd-ad9d-19f901514d5b`
- Payment مبلغ: `1000` minor units
- Refund جزئی: `400` minor units
- Refund تکمیلی: `600` minor units
- Reconciliation Run: `ad60a239-23d9-4c3c-bf9a-f7fb2600ffb4`

تمام داده‌ها در `OrderProDb` غیرProduction ایجاد/اصلاح شده‌اند.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت دقیق | توضیح |
|---|---|---|
| Payment ایجادشده | 🟢 تست‌شده | Sandbox QA و Integration موفق |
| Payment تکراری | 🟢 تست‌شده | Idempotency replay موفق |
| Callback تکراری | 🟡 نیمه‌اثبات‌شده | قرارداد/منطق داخلی موجود؛ Gateway واقعی اجرا نشده |
| Callback با مبلغ متفاوت | 🟡 نیمه‌اثبات‌شده | Conflict در مرز Idempotency اثبات شد؛ Callback واقعی هنوز اجرا نشده |
| Payment ناموفق | 🟡 نیمه‌اثبات‌شده | خطاهای Validation و مبلغ بیش از مانده اثبات شد؛ شکست Provider واقعی باقی است |
| Refund کامل | 🟢 تست‌شده | پس از Refund جزئی، وضعیت `refunded` ثبت شد |
| Refund جزئی | 🟢 تست‌شده | وضعیت `partially_refunded` و رکورد reversal ثبت شد |
| Credit ناکافی | 🟢 تست‌شده | Unit/Integration و مسیر Reservation/Release موفق |
| تطبیق Ledger | 🟡 نیمه‌اثبات‌شده | Reconciliation فعلی بدون issue؛ سناریوی مغایرت عمدی و recovery کامل هنوز اجرا نشده |
| Payment Gateway Sandbox | 🟡 نیمه‌اثبات‌شده | مسیر داخلی Sandbox موفق؛ Credential و Callback واقعی لازم است |

## موارد لازم برای سبزشدن کامل

1. فراهم‌کردن URL و Payload واقعی Gateway Sandbox در QA:
   - `ORDERPRO_E2E_PAYMENT_CALLBACK_URL`
   - `ORDERPRO_E2E_PAYMENT_CALLBACK_JSON`
2. اجرای Callback معتبر، تکراری، ناموفق و Payload با مبلغ متفاوت؛ بررسی Idempotency و وضعیت Payment/Invoice.
3. اجرای سناریوی واقعی Provider failure و Retry با Sandbox که پاسخ خطای قابل‌کنترل تولید کند.
4. ساختن یک داده QA با مغایرت کنترل‌شده در محیط دورریختنی، اجرای Reconciliation و تأیید کشف مغایرت؛ سپس پاک‌سازی داده.
5. اجرای مجدد همین گزارش پس از آماده‌شدن Credentialها. تا آن زمان Finance باید `NOT READY` باقی بماند.

## نتیجه نهایی

**۱۷۰ تست خودکار Pass و سناریوهای اصلی داخلی Finance موفق هستند، اما ماژول هنوز برای Production سبز کامل نیست.** مانع باقی‌مانده عمدتاً خارجی است: اتصال واقعی Gateway/Callback و تست شکست Provider. هیچ تغییر Production انجام نشده است.
