# Notification — گزارش آمادگی QA

## نسخه و محیط

- Repository: `D:\Projects\fullorderpro\OrderPro`
- Branch: `test-develop`
- Commit: `e8151b68`
- API: `http://localhost:5000`
- Database: `OrderProDb` غیرProduction
- Production code changed: **false**

## تست‌های خودکار

| لایه | Pass | Fail | Error | Skip |
|---|---:|---:|---:|---:|
| Unit | 19 | 0 | 0 | 0 |
| Contract | 2 | 0 | 0 | 0 |
| Integration | 2 | 0 | 0 | 0 |
| Architecture | 5 | 0 | 0 | 0 |
| **جمع** | **28** | **0** | **0** | **0** |

## Stage Smoke

اسکریپت زیر اجرا شد:

`D:\Projects\fullorderpro\OrderPro\scripts\qa\notification-stage-smoke.ps1`

اسکریپت با خطای زیر پایان یافت:

```text
Notification Stage smoke failed. Observed:
```

علت اول، خطای خود اسکریپت است: اسکریپت Correlationهای `base-sms`، `base-push` و `base-email` تولید می‌کند، اما Query را با Correlation پایه انجام می‌دهد؛ بنابراین رکوردها پیدا نمی‌شوند و `Observed` خالی می‌ماند.

## اجرای دستی Providerها

### SMS

- Enqueue با HTTP `202` انجام شد.
- Delivery ایجاد شد.
- Provider: `GhasedakSmsSender`
- وضعیت نهایی: `Failed`
- خطای Provider: HTTP `404` برای مسیر `/v2/send/simple`
- تحویل واقعی SMS اثبات نشد.

### Email

- Enqueue با HTTP `202` انجام شد.
- وضعیت نهایی: `Sent`
- Provider: `SmtpEmailSender`
- اما Host در تنظیمات QA خالی است و کد در این حالت از Console Provider استفاده می‌کند.
- بنابراین `Sent` فعلی به معنای تحویل واقعی Email نیست.

### Push

- Enqueue با HTTP `202` انجام شد اما مقدار `queued=0` برگشت.
- Subscription QA در Identity وجود دارد، ولی با Endpoint آزمایشی `qa.invalid` و کلیدهای Web Push غیرواقعی ثبت شده است.
- Push واقعی به Provider ارسال نشد.
- VAPID Public/Private Key در تنظیمات QA مقدار معتبر ندارد.

## وضعیت دیتابیس Notification

- جدول `notification.Deliveries` دارای رکوردهای SMS و Email ایجادشده است.
- Outbox Notification در بررسی فعلی رکورد Pending نداشت.
- Inbox دارای رکورد است، اما سناریوی Recovery و DLQ مستقل اجرا نشد.

## وضعیت قابلیت‌ها

| قابلیت | وضعیت دقیق | مدرک |
|---|---|---|
| SMS Enqueue | 🟢 | HTTP 202 و Delivery ایجاد شد |
| SMS واقعی | 🔴 | Ghasedak HTTP 404 روی مسیر فعلی |
| Push Enqueue | 🟡 | Endpoint فعال، اما `queued=0` با Subscription نامعتبر |
| Push واقعی | ⚪ | VAPID و Device Token واقعی وجود ندارد |
| Email Enqueue | 🟢 | HTTP 202 |
| Email واقعی | ⚪ | Console Provider استفاده شد، SMTP واقعی نیست |
| Sending/Pending | 🟡 | رکورد ایجاد می‌شود، مسیر کامل Provider ناقص است |
| Sent | 🟡 | Email محلی Sent است؛ تحویل واقعی اثبات نشده |
| Failed | 🟢 | SMS Provider Failure ثبت شد |
| Retry | 🟢 | Unit/Resilience Pass؛ Stage Provider Retry اجرا نشده |
| Callback به MarketingIntel | 🟡 | Client داخلی وجود دارد؛ Callback واقعی و Idempotency Stage اثبات نشده |
| Callback تکراری | 🟢 | Unit/Idempotency تست شده |
| Outbox/DLQ | 🟡 | ساختار وجود دارد؛ Recovery/DLQ واقعی اجرا نشده |

## مشکلات مهم تنظیمات

1. آدرس SMS فعلی با پاسخ HTTP 404 از Provider برمی‌گردد و باید با Endpoint رسمی Sandbox تطبیق داده شود.
2. تنظیمات Email فاقد SMTP Host و Credential Sandbox است؛ `Sent` فعلی فقط Console Provider است.
3. VAPID Public/Private Key در QA تنظیم نشده است.
4. Device Token با Endpoint جعلی `qa.invalid` و کلیدهای نامعتبر ساخته شده است.
5. اسکریپت Smoke فیلتر Correlation را اشتباه استفاده می‌کند.
6. در فایل‌های تنظیمات، Credentialهای Provider نباید به‌صورت Hardcoded یا Commit‌شده باقی بمانند؛ کلید موجود باید Rotate و از Secret Manager خوانده شود.
7. Callback تحویل Provider به‌صورت Endpoint عمومی Notification وجود ندارد؛ فقط Client داخلی ارسال نتیجه به MarketingIntel وجود دارد.

## وضعیت نهایی

```yaml
Unit: PASS
Contract: PASS
Integration: PASS
Architecture: PASS
SmsEnqueue: PASS
SmsRealDelivery: FAIL
PushEnqueue: PARTIAL
PushRealDelivery: BLOCKED
EmailEnqueue: PASS
EmailRealDelivery: BLOCKED
ProviderRetryStage: NOT_EXECUTED
DeliveryCallbackStage: NOT_EXECUTED
OutboxRecovery: NOT_EXECUTED
DlqRecovery: NOT_EXECUTED
Overall: NOT_READY
ProductionCodeChanged: false
```

## پیش‌نیاز سبزشدن کامل

1. اصلاح Query مربوط به Correlation در `notification-stage-smoke.ps1`.
2. تنظیم Endpoint و API Credential معتبر SMS Sandbox.
3. ثبت Device Token واقعی با Endpoint عمومی Web Push و کلیدهای معتبر `p256dh/auth`.
4. تنظیم VAPID Subject/PublicKey/PrivateKey در QA.
5. تنظیم SMTP Sandbox واقعی و تأیید تحویل Email.
6. اجرای Provider Callback معتبر، تکراری و نامعتبر.
7. اجرای Retry، Outbox و DLQ در محیط QA.
8. ثبت TraceId، Provider response و Delivery status در گزارش.
9. اجرای مجدد تمام تست‌ها و اعلام سبز فقط در صورت نبودن Fail یا Blocked.

