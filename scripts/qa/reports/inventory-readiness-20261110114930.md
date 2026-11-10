# Inventory — گزارش نهایی اجرای QA

## نسخه و محیط

- Repository: `D:\Projects\fullorderpro\OrderPro`
- Branch: `test-develop`
- Commit: `e8151b68`
- API: `http://localhost:5000`
- Database: `OrderProDb` غیرProduction
- Production code changed: **false**

## تست‌های خودکار

تست‌ها با اجرای مستقیم DLLهای Runner اجرا شدند.

| لایه | Pass | Fail | Error | Skip |
|---|---:|---:|---:|---:|
| Unit | 52 | 0 | 0 | 0 |
| Contract | 4 | 0 | 0 | 0 |
| Integration | 2 | 0 | 0 | 0 |
| Architecture | 27 | 0 | 0 | 0 |
| **جمع** | **85** | **0** | **0** | **0** |

## تست‌های QA/Stage

### Reservation Race

اسکریپت `scripts/qa/inventory-concurrency-stage-e2e.ps1` با داده واقعی QA اجرا شد.

```text
Inventory race/recovery gate passed.
SuccessfulReservations=1
Correlation=87d355b9-bb7a-4658-9483-d9b05192f1a4
```

نتیجه:

- از دو درخواست هم‌زمان فقط یک Reservation موفق شد.
- درخواست دوم به‌دلیل کمبود موجودی رد شد.
- موجودی منفی نشد.
- Reservation پس از Release آزاد شد.
- Idempotency در Release تأیید شد.

### داده QA

- Product: `79bfb77b-f430-4832-ab0a-ac26f5834502`
- Warehouse: `7970fca6-2f93-48d0-b4fa-4e7c17072eb6`
- OrderItem A: `07b80c0a-1685-4941-a0d6-c81d50122f6a`
- OrderItem B: `7af86527-367e-4ce7-800b-972643e60789`
- موجودی شروع: `OnHand=1, Reserved=0, Available=1`

### Audit

`GET /v1/inventory/admin/operations?page=1&pageSize=20` با HTTP 200 پاسخ داد و ۱۱ رکورد Audit برگرداند.

### Outbox/RabbitMQ Fault Injection

RabbitMQ در محیط QA متوقف شد و Reservation در زمان قطعی ارسال شد.

نتیجه مشاهده‌شده در دیتابیس:

```text
Before: Total=48, Pending=0
During: Reservation HTTP 200
After:  Total=48, Pending=0
```

هیچ پیام جدیدی در `[inventory].[OutboxMessages]` ایجاد نشد. بنابراین پیام معوق و Retry قابل اثبات نیست.

همچنین اسکریپت Health هنگام توقف RabbitMQ شکست خورد، چون `/health` همچنان HTTP 200 باقی ماند:

```text
Health remained green while RabbitMQ was intentionally stopped.
```

سرویس RabbitMQ پس از تست دوباره راه‌اندازی شد و `/health` به HTTP 200 برگشت.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت | نتیجه |
|---|---|---|
| ایجاد Warehouse | 🟢 | Fixture و تست خودکار موفق |
| ثبت Stock | 🟢 | Fixture و تست خودکار موفق |
| موجودی صفر | 🟢 | Unit/Integration موفق |
| Reservation پایه | 🟢 | API QA موفق |
| رزرو بیشتر از موجودی | 🟢 | Unit و Race موفق |
| رقابت دو سفارش | 🟢 | یک موفق، یک رد؛ بدون Oversell |
| آزادسازی Reservation | 🟢 | Release و Idempotency موفق |
| Audit موجودی | 🟡 | Endpoint موفق؛ Audit کامل همه مسیرها هنوز اثبات نشده |
| Outbox و Retry | 🔴 | هنگام قطعی RabbitMQ پیام Outbox ایجاد نشد |
| Health وابستگی RabbitMQ | 🔴 | هنگام قطعی Queue همچنان HTTP 200 بود |
| Saga Recovery | ⚪ | تست مستقل Stage وجود ندارد |

## وضعیت نهایی

```yaml
Unit: PASS
Contract: PASS
Integration: PASS
Architecture: PASS
ReservationRace: PASS
NoOversell: PASS
ReleaseIdempotency: PASS
AuditEndpoint: PASS
OutboxRetry: FAIL
RabbitMqHealthDegradation: FAIL
SagaRecovery: NOT_EXECUTED
Overall: NOT_READY
ProductionCodeChanged: false
```

## اقدامات لازم برای سبزشدن کامل

1. اطمینان از اینکه Reservation/Domain Event در تراکنش دیتابیس یک Outbox message ایجاد می‌کند.
2. اجرای Fault Injection با Queue قطع‌شده و تأیید `Pending > 0`.
3. راه‌اندازی Queue و تأیید اینکه Pending به صفر می‌رسد و پیام فقط یک‌بار مصرف می‌شود.
4. اضافه‌کردن تست مستقل Saga Recovery برای شکست Reservation، Commit، Release و Retry.
5. اصلاح Health Check تا قطع RabbitMQ را به‌درستی `503` یا وضعیت غیرسالم گزارش کند.
6. اجرای مجدد ۸۵ تست، Race، Outbox/Retry و Saga پس از اصلاحات.

