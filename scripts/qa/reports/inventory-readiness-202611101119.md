<div dir="rtl">

# گزارش اجرای مجدد Inventory با دادهٔ QA

تاریخ: ۲۰۲۶-۱۱-۱۰

## محدوده

- محیط: Local QA/Development روی `http://localhost:5000`
- Database: `OrderProDb` غیرProduction
- Branch: `test-develop`
- Commit: `e8151b68`
- هیچ داده‌ای در Production استفاده یا ایجاد نشد.

## داده‌های ایجادشده

| Entity | مقدار |
|---|---|
| QA Manifest | `scripts/qa/reports/qa-fixtures-20261110074706.json` |
| Customer | `c217a6e9-4a8d-463e-b172-c3d63412d87a` |
| Store | `f7b2f3bf-c26a-4282-b57f-96d8c63ca017` |
| Product | `79bfb77b-f430-4832-ab0a-ac26f5834502` |
| Vendor Product | `b7eb6aff-90d4-4ce9-93e4-37493f57e952` |
| Vendor Branch | `8203c623-fd9f-469f-bbcd-54fb099d9fe2` |
| Race Warehouse | `7970fca6-2f93-48d0-b4fa-4e7c17072eb6` |
| Race Stock | `25c44266-6e77-4106-b0a3-bc0c8957295a` |
| Stock شروع تست | OnHand=1، Reserved=0، Available=1 |
| Order A | `5d12024c-67f2-420a-ae3c-9543276bc3b3` |
| OrderItem A | `07b80c0a-1685-4941-a0d6-c81d50122f6a` |
| Order B | `ce561eb9-bd6c-4e77-8656-8d942628b013` |
| OrderItem B | `7af86527-367e-4ce7-800b-972643e60789` |

داده‌ها با پیشوند `QA-` و شناسهٔ یکتا ایجاد شدند. Token فقط در حافظهٔ همان اجرای PowerShell استفاده شد و در Manifest ذخیره نشد.

## نتایج اجرای مجدد

### تست‌های خودکار

| لایه | نتیجه |
|---|---:|
| Unit | ۵۲ Pass، ۰ Fail |
| Contract | ۴ Pass، ۰ Fail |
| Integration | ۲ Pass، ۰ Fail |
| Architecture | ۲۷ Pass، ۰ Fail |
| مجموع | ۸۵ Pass، ۰ Fail |

### Race واقعی Reservation

اسکریپت زیر با دادهٔ واقعی QA اجرا شد:

`D:\Projects\fullorderpro\OrderPro\scripts\qa\inventory-concurrency-stage-e2e.ps1`

نتیجه:

```text
Inventory race/recovery gate passed.
SuccessfulReservations=1
Correlation=8e227393-9faf-4b50-921d-e67831c5cffc
```

رفتار مشاهده‌شده:

- درخواست اول: Reservation موفق
- درخواست دوم: رد به‌دلیل نبود موجودی کافی
- موجودی هرگز منفی نشد
- مقدار Reserved پس از Race برابر ۱ شد
- پس از Release مقدار Reserved به ۰ و Available به ۱ برگشت

### Release و Idempotency

یک Reservation مستقل نیز برای بررسی Idempotency ساخته شد:

- Reservation: `1a63681c-892c-4d0c-9714-fc01e09a2d1b`
- Release اول: `isReplay=false`
- Release دوم با همان Idempotency Key: `isReplay=true`
- موجودی نهایی: OnHand=1، Reserved=0، Available=1

### Outbox و RabbitMQ Fault Injection

- RabbitMQ در محیط Local با `docker compose stop orderpro.queue` متوقف شد.
- در زمان قطعی RabbitMQ، ایجاد Reservation با HTTP 200 انجام شد.
- تعداد پیام‌های Pending در `[inventory].[OutboxMessages]` هنگام قطعی: ۰.
- پس از راه‌اندازی RabbitMQ نیز Pending برابر ۰ ماند و تعداد Outbox از ۴۸ افزایش پیدا نکرد.
- بنابراین این سناریو در وضعیت `FAIL` است: Reservation در زمان قطعی پذیرفته شد، اما مدرکی از ثبت پیام در Outbox و Retry پس از Recovery مشاهده نشد.
- Health نیز هنگام قطع RabbitMQ همچنان HTTP 200/Healthy ماند؛ اسکریپت Fault Injection به همین علت Fail شد.

این نتیجه نشان می‌دهد Outbox/Retry و Health Dependency باید جداگانه بررسی و اصلاح شوند؛ صرف وجود جدول و Job برای سبز اعلام‌کردن این قابلیت کافی نیست.

## اصلاح تست QA

در اسکریپت Race، پاسخ API رزرو با فیلد `reservationId` برمی‌گشت، اما اسکریپت فقط `Response.id` را می‌خواند؛ بنابراین Release خودکار انجام نمی‌شد. این مورد در فایل تست QA اصلاح شد:

```powershell
$reservationId = if ($item.Response.reservationId) { $item.Response.reservationId } else { $item.Response.id }
```

این تغییر فقط در اسکریپت QA است و Production را تغییر نمی‌دهد.

## مشکلات باقی‌مانده

1. اجرای استاندارد `dotnet test` هنوز به‌دلیل ناسازگاری Runner، `Zero tests ran` و Exit Code 5 می‌دهد؛ اجرای مستقیم DLLها موفق است.
2. اسکریپت عمومی `seed-qa-fixtures.ps1` پنج خطا داشت:
   - سه endpoint اختصاص نقش با HTTP 404
   - payload قدیمی افزودن Cart Item با HTTP 400
   - Checkout وابسته به همان خطا با HTTP 400
3. برای Race موجودی، دادهٔ لازم ایجاد و تست شد؛ اما Outbox/RabbitMQ Fault Injection و Saga Recovery هنوز در این اجرا انجام نشده‌اند.

## وضعیت نهایی Inventory

```yaml
Unit: PASS
Contract: PASS
Integration: PASS
Architecture: PASS
WarehouseAndStockQAData: PASS
ReservationRace: PASS
NoOversell: PASS
ReleaseAfterRace: PASS
ReleaseIdempotency: PASS
AuditEndpointEvidence: PASS
StandardDotnetTestRunner: NOT_READY
OutboxRetryFaultInjection: FAIL_NO_PENDING_MESSAGE
RabbitMqHealthDegradation: FAIL_HEALTH_REMAINED_200
SagaRecovery: NOT_EXECUTED
Overall: NOT_READY
ProductionCodeChanged: false
```

</div>
