<div dir="rtl">

# گزارش بررسی ماژول Inventory

تاریخ اجرا: ۲۰۲۶-۱۱-۱۰

## نسخه و محیط

- Branch: `test-develop`
- Commit: `e8151b68`
- Backend: `D:\Projects\fullorderpro\OrderPro`
- محیط: Local QA/Development؛ بدون دسترسی یا تغییر در Production
- Fixture QA موجود است و شامل Warehouse و Stock است.

## خلاصه اجرای تست‌ها

| لایه | نتیجه |
|---|---:|
| Unit | ۵۲ تست Pass، ۰ Fail، ۰ Skip |
| Contract | ۴ تست Pass، ۰ Fail، ۰ Skip |
| Integration | ۲ تست Pass، ۰ Fail، ۰ Skip |
| Architecture | ۲۷ تست Pass، ۰ Fail، ۰ Skip |
| مجموع اجرای مستقیم DLLهای تست | ۸۵ Pass، ۰ Fail |
| اجرای استاندارد `dotnet test` | قابل‌اعتماد نیست؛ هر ۴ پروژه با `Zero tests ran` و exit code 5 برگشتند |
| Stage Inventory Concurrency | Blocked؛ شناسه‌ها و Token لازم تنظیم نشده‌اند |

نکتهٔ مهم: پروژه‌های Inventory از `xunit.v3.mtp-v2` و خروجی `Exe` استفاده می‌کنند. اجرای مستقیم DLL تست‌ها ۸۵ تست را اجرا و سبز کرد؛ اما `dotnet test` تستی اجرا نکرد. بنابراین Gate استاندارد Runner هنوز سبز نیست.

## وضعیت سناریوها

| قابلیت | نتیجه فعلی | مدرک و توضیح |
|---|---|---|
| ایجاد Warehouse | 🟢 خودکار | Fixture QA و تست‌های Domain/Architecture موجود است؛ اجرای Stage ایجاد Warehouse در این نوبت انجام نشد. |
| ثبت Stock | 🟢 خودکار | تست‌های Receipt، Stock و Handler پاس شدند؛ Fixture QA نیز Stock دارد. |
| موجودی صفر | 🟢 Unit | تست‌های `StockDefaults` و سناریوهای موجودی صفر پاس شدند. |
| Reservation | 🟢 Unit/Contract | رزرو موفق، رزرو بیش از Available، Commit و Release در تست‌های Unit پاس شدند؛ Contract وضعیت Replay را پوشش می‌دهد. |
| رزرو بیشتر از موجودی | 🟢 منطق محلی / 🟡 محیط واقعی | تست‌های `ReservationCannotOversellAvailableBalance` و shortfall پاس شدند؛ رقابت واقعی HTTP اجرا نشده است. |
| رقابت دو سفارش برای آخرین کالا | 🔴 Blocked | اسکریپت `scripts/qa/inventory-concurrency-stage-e2e.ps1` اجرا نشد چون این مقادیر وجود نداشتند: `ORDERPRO_E2E_INVENTORY_ACCESS_TOKEN`، `ORDERPRO_E2E_PRODUCT_ID`، `ORDERPRO_E2E_WAREHOUSE_ID` و دو `ORDER_ITEM_ID`. |
| آزادسازی Reservation بعد از Payment ناموفق | 🟢 Unit / 🟡 Stage | `PaymentFailureReservationRecoveryTests` و expiry/release پاس شدند؛ مسیر واقعی Finance Sandbox در این نوبت اجرا نشد. |
| Audit تغییر موجودی | 🟡 نیمه‌اثبات‌شده | Kardex، Movement، idempotency و immutable operation در Unit/Integration پاس شدند؛ خواندن Audit از API Stage و تطبیق Trace/DB اجرا نشد. |
| Outbox و Retry | 🟡 زیرساخت موجود، بدون اثبات Stage | `ProcessOutboxJob`، Inbox/Outbox migration و idempotent consumer در کد موجودند؛ تست Integration فقط مدل را بررسی می‌کند و Fault Injection/RabbitMQ Retry اجرا نشده است. |
| Saga Recovery | ⚪ اثبات‌نشده | تست مستقل مسیر کامل Reservation → Payment Failure → Release → Recovery و اجرای Stage پس از بازگشت سرویس مشاهده نشد. |

## پوشش تست‌های موجود

### Unit

سناریوهای زیر در تست‌های خودکار پوشش دارند:

- جلوگیری از oversell و shortfall
- Commit، Release و Reverse رزرو
- idempotency دریافت Stock و Reservation
- موجودی صفر و موجودی پس از Release
- FEFO، Lot expiry و quarantine
- ثبت Kardex و عدم تغییر Movement/Operation پس از ثبت
- انتقال موجودی و Cycle Count
- آزادسازی رزرو در پرداخت ناموفق
- تحویل ناقص و اصلاح موجودی Return

### Contract

- قرارداد JSON و camelCase
- وضعیت Replay رزرو
- کنترل RowVersion و concurrency
- idempotency و عدم پذیرش Tenant/Actor در درخواست‌های اداری

### Integration

- مدل EF و schema `inventory`
- unique indexهای Stock و Reservation
- RowVersion و concurrency token
- جلوگیری از Mutation در Kardex و InventoryOperation
- وجود جداول مشترک Inbox/Outbox در migration بررسی شده، اما پردازش واقعی پیام اجرا نشده است.

### Architecture

- جداسازی Domain/Application/Infrastructure/Presentation
- sealed بودن Handlerها و Consumerها
- قواعد نام‌گذاری و وابستگی لایه‌ها

## مانع اصلی Stage

اسکریپت Race موجودی عمداً به داده‌های واقعی QA نیاز دارد. مقدارهای لازم در محیط فعلی تنظیم نشده‌اند و Order Itemهای معتبر برای دو درخواست رقیب موجود نیستند. در نتیجه، نمی‌توان نتیجهٔ «یک رزرو موفق و یک Conflict/Failure» را اعلام کرد.

## نتیجه نهایی

```yaml
Unit: PASS
Contract: PASS
Integration: PASS
Architecture: PASS
StandardDotnetTestRunner: FAIL_ZERO_TESTS
InventoryConcurrencyStage: BLOCKED
AuditStage: NOT_EXECUTED
OutboxRetryStage: NOT_EXECUTED
SagaRecoveryStage: NOT_EXECUTED
Overall: NOT_READY
ProductionCodeChanged: false
```

## اقدامات لازم برای سبزشدن کامل

1. Runner رسمی پروژه‌های xUnit v3 را اصلاح کنید تا `dotnet test` واقعاً تست‌ها را اجرا کند و Zero tests ندهد.
2. در QA دو Customer، دو Order معتبر، دو OrderItem برای یک Product، Warehouse با موجودی دقیق ۱ و Token دارای Permission لازم ایجاد کنید.
3. متغیرهای اسکریپت `inventory-concurrency-stage-e2e.ps1` را تنظیم و Race را اجرا کنید؛ انتظار: یک Success، یک Conflict/InsufficientStock، بدون oversell.
4. وضعیت Reservation، Stock، InventoryOperation و Trace ID هر دو درخواست را از API و دیتابیس تطبیق دهید.
5. Payment Sandbox را برای سناریوی Failure فعال کنید و Release رزرو را در مسیر واقعی Checkout/Payment اثبات کنید.
6. RabbitMQ را در QA قطع و وصل کنید و Outbox، Retry، Inbox idempotency و DLQ را با پیام واقعی بررسی کنید.
7. Saga Recovery را با توقف سرویس وابسته، بازگشت سرویس و پردازش پیام معوق اجرا کنید.

</div>
