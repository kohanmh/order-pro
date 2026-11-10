# Notification — اقدامات QA بدون تغییر Production

## کارهای انجام‌شده

1. اسکریپت `notification-stage-smoke.ps1` اصلاح شد تا هر Correlation واقعی (`-sms`، `-push`، `-email`) را جداگانه Query کند.
2. اسکریپت اکنون مقدار `queued` هر کانال را بررسی می‌کند.
3. اگر Push با `queued=0` برگردد، علت مورد انتظار را صریح گزارش می‌کند.
4. Fixture ساز QA برای Push اصلاح شد تا `p256dh` و `auth` از نظر ساختاری معتبر باشند؛ Endpoint همچنان `qa.invalid` است و برای تحویل واقعی استفاده نمی‌شود.
5. Smoke پس از اصلاح اجرا شد و اکنون خطای واقعی را نشان می‌دهد:

```text
Push was not queued. A valid active device subscription and valid Web Push keys are required. Response: {"queued":0}
```

6. اجرای دستی Providerها انجام شد:

```text
SMS: Failed / GhasedakSmsSender / HTTP 404
Email: Sent / Console Provider
Push: queued=0 / no delivery created
```

## کارهای باقی‌مانده که بدون کد Production قابل انجام نیستند

- دریافت و تنظیم Credential معتبر SMS Sandbox
- تهیه Device Token واقعی از مرورگر/اپلیکیشن و Endpoint عمومی Web Push
- تولید و تنظیم VAPID واقعی در QA
- دریافت SMTP Host/User/Password آزمایشی
- فراهم‌کردن Callback واقعی Provider
- اجرای Retry و DLQ با Provider واقعی یا شبیه‌ساز Stage

## نتیجه

خطای اسکریپت QA برطرف شد و اکنون Fail واقعی Provider از خطای تست جدا شده است. وضعیت Notification همچنان `NOT READY` است، اما هیچ کد Production تغییر نکرده است.

