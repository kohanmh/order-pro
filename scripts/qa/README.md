# Production-readiness test gates

این پوشه تست‌هایی را نگه می‌دارد که فقط با Unit Test قابل اثبات نیستند.

## اجرای یکپارچه همه Gateها

برای اجرای Regression و همه Gateهای قابل‌اجرا و تولید گزارش JSON/Markdown:

```powershell
powershell -File .\scripts\qa\run-all-gates.ps1
```

اگر Token یا داده‌های Stage تنظیم نشده باشد، آن Gate به‌صورت `BLOCKED` ثبت می‌شود و هیچ Secretی در گزارش نوشته نمی‌شود. گزارش‌ها در `scripts/qa/reports` ذخیره می‌شوند.

فهرست سناریوها و معیار هر تست در `scenario-catalog.json` نگهداری می‌شود.

## تست Assistant و Mobile

متغیرهای لازم را تنظیم کنید:

```powershell
$env:ORDERPRO_E2E_ACCESS_TOKEN = '<stage token>'
$env:ORDERPRO_E2E_CUSTOMER_ID = '<customer id>'
$env:ORDERPRO_E2E_STORE_ID = '<store id>'
$env:ORDERPRO_E2E_PRODUCT_ID = '<product id>'
powershell -File .\scripts\qa\assistant-e2e.ps1
```

## ارزیابی کیفیت پاسخ Assistant/LLM

Dataset قابل version-control در `datasets/assistant-quality.jsonl` است. اجرا روی cart-read متوقف نمی‌شود؛ هر سناریو جداگانه `Pass`، `Fail` یا `Blocked` می‌گیرد و Input، پاسخ، ابزار، نشانگرها، وضعیت Cart/Finance، Trace و زمان در `reports/assistant-quality-*.json` ذخیره می‌شود. فقط `Fail` کد خروج ۱ می‌دهد.

```powershell
powershell -File .\scripts\qa\assistant-quality-eval.ps1
```

## Identity، OTP و جداسازی Customer

این تست Login، Refresh Token، Installation/Device، OTP واقعی، جداسازی Customer و Logout را اجرا می‌کند:

```powershell
$env:ORDERPRO_E2E_IDENTITY_USERNAME = '<stage username>'
$env:ORDERPRO_E2E_IDENTITY_PASSWORD = '<stage password>'
$env:ORDERPRO_E2E_IDENTITY_MOBILE = '<stage mobile>'
$env:ORDERPRO_E2E_IDENTITY_OTP_CODE = '<code received by SMS>'
$env:ORDERPRO_E2E_OTHER_CUSTOMER_ID = '<another customer id>'
powershell -File .\scripts\qa\identity-customer-stage-e2e.ps1
```

## Cart، Checkout، Inventory و Finance

این گیت ایجاد Cart، افزودن محصول، بررسی قیمت، Preview، Checkout، Idempotency replay و Poll کردن وضعیت سفارش را اجرا می‌کند:

```powershell
$env:ORDERPRO_E2E_PAYMENT_METHOD_ID = '<payment method id>'
$env:ORDERPRO_E2E_DELIVERY_METHOD_ID = '<delivery method id>'
$env:ORDERPRO_E2E_OFFER_ID = '<optional personalized offer id>'
powershell -File .\scripts\qa\core-order-flow-stage-e2e.ps1
```

در صورت تنظیم `ORDERPRO_E2E_OFFER_ID`، Offer قبل از Checkout روی Cart اعمال می‌شود؛ با تنظیم `ORDERPRO_E2E_EXPECTED_OFFER_PRICE` قیمت آن نیز assert می‌شود.

## FieldSales و Driver

این تست Assisted Order، تکرار idempotent، تحویل با GPS/Proof و در صورت ارائهٔ شناسه‌ها مرجوعی جزئی را بررسی می‌کند:

```powershell
$env:ORDERPRO_E2E_VISIT_ID = '<visit id>'
$env:ORDERPRO_E2E_ROUTE_STOP_ID = '<route stop id>'
$env:ORDERPRO_E2E_ROUTE_STOP_ROW_VERSION = '<row version>'
powershell -File .\scripts\qa\fieldsales-driver-stage-e2e.ps1
```

برای اجرای تغییر وضعیت واقعی Visit، از گزینهٔ زیر فقط روی Visit قابل‌تست استفاده کنید:

```powershell
powershell -File .\scripts\qa\fieldsales-driver-stage-e2e.ps1 -AllowVisitMutation
```

## Finance، Reservation و رقابت هم‌زمان

```powershell
powershell -File .\scripts\qa\finance-stage-e2e.ps1
powershell -File .\scripts\qa\inventory-concurrency-stage-e2e.ps1
powershell -File .\scripts\qa\ordering-concurrency-stage-e2e.ps1
```

این سه گیت به‌ترتیب Payment/Refund/Credit/Reconciliation، رقابت Reservation و رقابت Checkout را بررسی می‌کنند. برای Callback واقعی درگاه، متغیرهای `ORDERPRO_E2E_PAYMENT_CALLBACK_URL` و `ORDERPRO_E2E_PAYMENT_CALLBACK_JSON` نیز لازم است.

برای Race موجودی، دو OrderItem واقعی از همان Product را نیز با متغیر ORDERPRO_E2E_ORDER_ITEM_IDS تنظیم کنید:

```powershell
$env:ORDERPRO_E2E_ORDER_ITEM_IDS = '<order-item-1>,<order-item-2>'
```

## Health gate

```powershell
powershell -File .\scripts\qa\health-gate.ps1
```

این تست عمداً روی HTTP 503 شکست می‌خورد تا `uri-group` یا Discover endpoint اصلاح شود.

## Security gate

این گیت فقط درخواست‌های خواندنی می‌فرستد و به داده‌ای تغییر نمی‌دهد. دسترسی ناشناس، توکن خراب، جداسازی Customer از Driver/Finance Admin و در صورت وجود توکن ادمین، دسترسی مجاز ادمین را بررسی می‌کند:

```powershell
$env:ORDERPRO_E2E_ACCESS_TOKEN = '<customer token>'
$env:ORDERPRO_E2E_ADMIN_ACCESS_TOKEN = '<admin token>'
powershell -File .\scripts\qa\security-stage-gate.ps1
```

نبودن توکن ادمین عمداً `BLOCKED` گزارش می‌شود و به‌معنای قبولی مجوز ادمین نیست.

## Load

```powershell
powershell -File .\scripts\qa\load-stage-gate.ps1
```

این Gate در صورت نبودن k6 یا داده‌های QA، به‌صورت `BLOCKED` متوقف می‌شود و هیچ بار مصنوعی ارسال نمی‌کند.

## Offer و قیمت تخفیفی در Cart

این تست، Offer را واقعاً روی Cart اعمال می‌کند و قیمت واحد خط محصول را با قیمت مورد انتظار مقایسه می‌کند:

```powershell
$env:ORDERPRO_E2E_ACCESS_TOKEN = '<stage token>'
$env:ORDERPRO_E2E_CUSTOMER_ID = '<customer id>'
$env:ORDERPRO_E2E_STORE_ID = '<store id>'
$env:ORDERPRO_E2E_OFFER_ID = '<offer id>'
$env:ORDERPRO_E2E_PRODUCT_ID = '<product id>'
$env:ORDERPRO_E2E_EXPECTED_OFFER_PRICE = '850000'
powershell -File .\scripts\qa\offer-cart-e2e.ps1
```

در صورت اختلاف قیمت، اسکریپت با خطا متوقف می‌شود و مقدار مورد انتظار و واقعی را گزارش می‌کند.

## Catalog، Pricing، Engagement و MarketingIntel

این گیت، اتصال HTTP محیط Stage و در دسترس بودن Endpointهای قابلیت، قیمت‌گذاری، کمپین/تخفیف و داشبورد هوش بازاریابی را بررسی می‌کند:

```powershell
$env:ORDERPRO_E2E_ACCESS_TOKEN = '<stage token>'
powershell -File .\scripts\qa\catalog-pricing-engagement-intelligence-stage-e2e.ps1
```

برای بررسی محصول واقعی نیز `ORDERPRO_E2E_PRODUCT_ID` را تنظیم کنید.

## تحویل واقعی SMS، Push و Email در Stage

این تست سه پیام تراکنشی را صف می‌کند و از گزارش Delivery تا وضعیت `Sent` را polling می‌کند:

```powershell
$env:ORDERPRO_E2E_ACCESS_TOKEN = '<stage token>'
$env:ORDERPRO_E2E_NOTIFICATION_USER_ID = '<user id>'
$env:ORDERPRO_E2E_NOTIFICATION_MOBILE = '<stage mobile>'
$env:ORDERPRO_E2E_NOTIFICATION_EMAIL = '<stage email>'
powershell -File .\scripts\qa\notification-stage-smoke.ps1
```

برای Push، کاربر باید device token معتبر داشته باشد؛ برای SMS/Email نیز credential واقعی Sandbox/Stage لازم است.

## RabbitMQ fault injection

فقط روی Development/Stage اجرا شود:

```powershell
powershell -File .\scripts\qa\rabbitmq-fault-injection.ps1 -AllowInterruption
```

## Backup، Restore و Rollback

فقط روی دیتابیس QA قابل‌دورریختن:

```powershell
powershell -File .\scripts\qa\backup-restore-rollback.ps1 -Database OrderProQa -AllowDatabaseMutation
```

اسکریپت دیگر نام پیش‌فرض Production ندارد؛ نام سرور و دیتابیس QA باید صریحاً ارائه شود و نام دیتابیس باید شامل `qa`، `test`، `stage`، `dev` یا `disposable` باشد. برای Restore واقعی، `-RestoreDatabase` را روی دیتابیس دورریختنی جداگانه تنظیم کنید.

## گزارش تجمیعی

پس از اجرای Fixture و Gateها، گزارش قابل تحویل را بسازید:

```powershell
powershell -File .\scripts\qa\build-qa-readiness-report.ps1
```

خروجی در `scripts/qa/reports/qa-readiness-consolidated.md` ذخیره می‌شود.

تست‌های SMS، Push، Email و Payment باید با credential و Sandbox واقعی Stage اجرا شوند؛ Unit Test فقط قرارداد Provider و رفتار Retry را بررسی می‌کند.
