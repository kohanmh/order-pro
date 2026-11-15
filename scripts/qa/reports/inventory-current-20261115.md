<div dir="rtl" align="right">

# بازآزمایی Inventory — ۱۵ نوامبر ۲۰۲۶

مبنا: شاخهٔ `develop-test`، کامیت `2faa944d`، API و دادهٔ محلی QA. کد Production تغییر نکرد.

## تست‌های خودکار

| لایه | پاس | شکست |
|---|---:|---:|
| Architecture | ۲۷ | ۰ |
| Contract | ۴ | ۰ |
| Integration | ۲ | ۰ |
| Unit | ۵۲ | ۰ |
| **مجموع** | **۸۵** | **۰** |

## رقابت واقعی موجودی

از Fixture تازهٔ `QA-20261115055416` استفاده شد. دو کاربر QA با Customer و Store مجزا هرکدام همان Product را به Cart افزودند؛ هر دو Checkout Preview پاسخ HTTP 200 داشتند. موجودی قابل‌فروش Stock آزمایشی با یک Adjustment دارای Audit به ۱ رسید.

دو Checkout به‌صورت هم‌زمان ارسال شد: یکی HTTP 200 و Order `59fb11f5-720c-44f5-a714-72875e0a6bd3` ساخت که به `Approved` رسید؛ درخواست رقیب **HTTP 500** داد. موجودی بعد از پردازش `onHand=2`، `reserved=2` (یکی مربوط به سفارش قبلی QA) و `available=0` بود. موجودی منفی یا رزرو بیش از موجودی مشاهده نشد، اما Gate رقابت به‌علت HTTP 500 **Fail** است. [Cartهای آزمایشی](inventory-race-carts-20261115.json)، [تنظیم Stock](inventory-race-stock-20261115.json)، [پاسخ‌های هم‌زمان](inventory-checkout-race-20261115.json).

تلاش مجدد Checkout بازنده پس از پرشدن ظرفیت، ابتدا HTTP 200 و `PendingReservation` برگرداند، اما Order `9fa7cd1d-ea9f-477a-bdf6-279855ad28b9` بعد از پردازش به `Cancelled` رسید. برای این Order هیچ Reservation ثبت نشد و `available=0` باقی ماند. این رفتار، **عدم فروش بیش از موجودی و مسیر لغو پس از شکست رزرو** را نشان می‌دهد؛ پاسخ اولیهٔ HTTP 200 برای سفارشی که بعداً لغو می‌شود باید در قرارداد API و UI روشن باشد. [مدرک تلاش مجدد](inventory-checkout-retry-20261115.json).

## Audit

Adjustment موجودی با Correlation ID مستقل در `inventory/admin/movements` پیدا شد. حرکت‌های Opening، دو Reservation و Adjustment برای همان Stock نیز قابل خواندن بودند. بنابراین **Audit همین تغییر و رزروها در QA پاس شد**؛ این نتیجه پوشش همهٔ انواع حرکت موجودی نیست. [مدرک Audit](inventory-audit-20261115.json) و [حرکت‌ها](inventory-race-movements-20261115.json).

## Saga Recovery

در بازآزمایی، RabbitMQ اختصاصی QA روی پورت `5674` و API محلی متصل به آن اجرا شد. Broker مشترک دست‌نخورده ماند. یک Cart مستقل QA ساخته شد و در زمان قطع Broker، Health از HTTP 200 به 503 رفت. Checkout با HTTP 200، Order `772f2a50-b125-4120-a439-7f0fd2586662` را در وضعیت `PendingReservation` ثبت کرد؛ وضعیت Order هنگام قطعی `Pending` بود.

پس از روشن‌شدن **همان Broker پایدار**، Health به HTTP 200 برگشت. `OrderSubmittedDomainEvent` از Outbox بخش Ordering پردازش شد؛ `InventoryReservationRequestedIntegrationEvent` به Inbox بخش Inventory رسید و پردازش شد؛ سپس `InventoryReservedDomainEvent` از Outbox بخش Inventory پردازش شد. سفارش در نهایت به `Approved` رسید و موجودی قابل‌فروش از ۱ به صفر رسید. **این مسیر قطع، نگهداری پیام و بازیابی Saga در QA پاس شد.** [Fixture](inventory-saga-durable-fixture-20261115.json)، [پاسخ Checkout هنگام قطعی](inventory-saga-durable-outage-20261115.json) و [نتیجهٔ نهایی](inventory-saga-durable-result-20261115.json).

یک تلاش مقدماتی با Broker موقت که هنگام توقف حذف و از نو ساخته می‌شد، Order را در `Pending` باقی گذاشت. آن آزمایش به‌دلیل حفظ‌نشدن وضعیت Broker، مدرک Pass محسوب نمی‌شود؛ Order آزمایشی باقی‌مانده پس از آزمایش با API به `Cancelled` منتقل شد. نتیجهٔ معتبر، آزمایش Broker پایدار بالاست. سناریوهای طولانی‌مدت، چندبار قطع‌وصل و DLQ در این اجرا پوشش داده نشدند.

## علت HTTP 500 رقابت Checkout

Race با اسکریپت QA مستقل دوباره اجرا شد: یک درخواست HTTP 200 و Order `Approved`، درخواست رقیب HTTP 500؛ موجودی قابل‌فروش صفر و بدون فروش اضافه. در لاگ API، SQL Server خطای `1205` ثبت کرده است: یکی از تراکنش‌های هم‌زمان قربانی Deadlock شده است. `DbUpdateException` داخل `InvalidOperationException` پیچیده شده و در `OrderingDbContext.ExecuteAsync` به `Result` کنترل‌شده تبدیل نشده است؛ خروجی به `CheckoutCartCommandHandler` در خط ۱۹۹ می‌رسد و نهایتاً HTTP 500 می‌شود. [مدرک اجرای Race](inventory-race-repro-20261115093716.json) و [اسکریپت بازتولید](../inventory-checkout-race-repro.ps1).

برای Cursor: در `OrderingDbContext.ExecuteAsync` خطای SQL شمارهٔ `1205` را حتی وقتی در `DbUpdateException`/`InvalidOperationException` پیچیده شده مدیریت کنید. سیاست محدود Retry یا پاسخ Conflict مشخص داشته باشید؛ اجرای دوباره باید کل تراکنش و Idempotency/Reservation را یکپارچه در نظر بگیرد. سپس تست Integration برای دو Checkout هم‌زمان اضافه کنید که HTTP 500 برنگردد، فقط یک Order نهایی تأیید شود و Stock منفی یا بیش‌رزرو نشود. فعال‌کردن عمومی Retry بدون بررسی مرز تراکنش و Idempotency کافی نیست.

**وضعیت کلی Inventory: `NOT READY`.** Audit و بازیابی Saga در سناریوهای اجراشده پاس شدند؛ HTTP 500 رقابت Checkout همچنان مانع اصلی است.

</div>
