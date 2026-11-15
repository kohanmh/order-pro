<div dir="rtl">

# گزارش اجرای MarketingIntel: Trigger، Journey و تحویل پیام

## نسخه و محیط

- شاخهٔ Backend: `develop-test`
- محیط اجرا: `Local` روی دیتابیس غیرProduction به نام `OrderProDb`
- زمان اجرای E2E: `2026-11-15 14:32:35` به وقت تهران
- API: `http://localhost:5000`
- Keycloak: نمونهٔ QA محلی روی `http://localhost:18080`
- هیچ فایل Production در این اجرا تغییر نکرد.

## نتیجهٔ تست‌های خودکار

| لایه | Pass | Fail | نتیجه |
| --- | ---: | ---: | --- |
| Unit | ۲۰ | ۰ | ✅ Pass |
| Contract | ۲ | ۰ | ✅ Pass |
| Integration | ۲ | ۰ | ✅ Pass |
| Architecture | ۲ | ۰ | ✅ Pass |
| مجموع | ۲۶ | ۰ | ✅ Pass |

## داده‌های QA ساخته‌شده

| داده | شناسه |
| --- | --- |
| Segment | `f0999957-7cb6-4400-a588-e13670b75845` |
| Segment Membership | `9e8266e0-2617-40d1-995a-534937477f03` |
| Journey | `7cb4ee24-5bb5-4b42-8696-21c17450a37c` |
| Journey Run | `417dd699-6dcc-401d-997b-cec81f117078` |
| Consent | `8a828cef-2ad1-4561-b1e8-d5bf74d240b1` |
| Campaign | `1cbb2419-d081-4f39-bb41-44c4212c5136` |
| Campaign Execution | `5e939c85-8308-44e7-bca7-ecad77bf9899` |
| MarketingIntel Delivery | `dd264604-a31c-43b1-ba3f-e962a8882335` |
| Customer Event | `65317a5c-f370-46a2-b3de-3aebf5d8f225` |

تمام داده‌ها با پیشوند `QA-E2E` یا کلید `QA-TRIGGER` در دیتابیس QA ساخته شدند.

## نتیجهٔ سناریوهای واقعی

| سناریو | انتظار | نتیجهٔ واقعی | وضعیت |
| --- | --- | --- | --- |
| ایجاد Segment | HTTP 200 و شناسه | HTTP 200 و شناسه ساخته شد | ✅ Pass |
| افزودن Customer/User به Segment | HTTP 200 | HTTP 200 | ✅ Pass |
| ایجاد Journey | HTTP 200 | HTTP 200 | ✅ Pass |
| شروع Journey Run | HTTP 200 | HTTP 200 | ✅ Pass |
| Advance به مرحلهٔ Notification | HTTP 204 | HTTP 204؛ `Step=notification` | ✅ Pass |
| Complete Journey | وضعیت `Completed` | دیتابیس `Completed` | ✅ Pass |
| ثبت Consent بازاریابی | HTTP 200 | HTTP 200 | ✅ Pass |
| ایجاد Campaign | HTTP 200 | HTTP 200 | ✅ Pass |
| Submit Campaign | HTTP 204 | HTTP 204 | ✅ Pass |
| Approve Campaign | HTTP 204 | HTTP 204 | ✅ Pass |
| Launch Campaign | HTTP 204 و `Running` | HTTP 204 و `Running` | ✅ Pass |
| ساخت Assignment از Segment | یک Assignment | Assignment ساخته شد | ✅ Pass |
| Process Campaign | Execution با وضعیت Sent | `processed=1` و Execution=`Sent` | ✅ Pass |
| ساخت Delivery داخلی | Delivery ساخته شود | Delivery در MarketingIntel ساخته شد | ✅ Pass |
| Idempotency رویداد | Event تکراری دوباره ساخته نشود | هر دو درخواست شناسهٔ یکسان برگرداندند | ✅ Pass |
| Trigger خودکار Journey از Event | Event باید Journey را شروع کند | هیچ پیاده‌سازی Trigger یا اتصال Event→Journey وجود ندارد | ❌ Fail |
| ارسال Delivery به Notification | رکورد متناظر در Notification ساخته شود | تعداد رکورد Notification برای اجرای جدید: `0` | ❌ Fail |
| تحویل به Provider | Provider و ExternalId ثبت شوند | هر دو مقدار خالی هستند | ❌ Fail |
| Delivery Callback | Callback بتواند Delivery را پیدا کند | Handler فقط با `ExternalId` جست‌وجو می‌کند، ولی ExternalId خالی است | ❌ Fail |

## مدرک دیتابیس

```text
JourneyRun|Completed|notification|2026-11-15T11:02:36.0385615|2026-11-15T11:02:36.2248949
Event|65317A5C-F370-46A2-B3DE-3AEBF5D8F225|cart.abandoned|QA-TRIGGER-20261115143235
CampaignExecution|Sent||5E939C85-8308-44E7-BCA7-ECAD77BF9899
MIDelivery|Queued|<empty>|<empty>|DD264604-A31C-43B1-BA3F-E962A8882335
NotificationCount|0
```

## علت فنی شکست زنجیره

۱. `TrackCustomerEventCommandHandler` فقط Event را ذخیره و Webhook را Dispatch می‌کند؛ هیچ Rule Engine یا Handler برای تطبیق Event با Triggerهای Journey و ساخت خودکار `JourneyRun` وجود ندارد.

۲. تعریف Journey فعلاً JSON را نگه می‌دارد، اما مرحله‌های آن تفسیر و اجرا نمی‌شوند. Advance فقط نام Step را روی Journey Run ثبت می‌کند.

۳. `ProcessCampaignExecutionsCommandHandler` یک `ChannelDeliveryLog` با وضعیت `Queued` داخل MarketingIntel می‌سازد، اما درخواست یا Integration Event متناظری برای ایجاد Delivery در ماژول Notification منتشر نمی‌کند.

۴. Delivery تازه‌ساخته‌شده `ExternalId` و `Provider` ندارد. Callback با `ExternalId` جست‌وجو می‌کند؛ بنابراین بدون مرحلهٔ ارسال واقعی، Callback قابل اعمال نیست.

## تغییرات لازم در کد اصلی برای سبزشدن

۱. افزودن Trigger Engine که Event ثبت‌شده را با Journeyهای فعال و Triggerهای تعریف‌شده تطبیق دهد و `JourneyRun` را با Idempotency Key یکتا بسازد.

۲. افزودن Journey Executor برای اجرای واقعی Stepها، حداقل Stepهای شرط، انتظار، Notification و پایان؛ نه صرفاً ذخیرهٔ نام Step.

۳. تعریف قرارداد بین MarketingIntel و Notification؛ ترجیحاً Integration Event/Outbox شامل `CampaignId`، `ExecutionId`، `UserId`، Channel، عنوان، متن و Idempotency Key.

۴. ساخت Delivery در Notification از روی قرارداد بالا و برگشت/ثبت شناسهٔ خارجی قابل ردیابی.

۵. ذخیرهٔ `Provider` و `ExternalId` در `ChannelDeliveryLog` و سپس پشتیبانی از Callbackهای `Sent`، `Failed` و `Delivered`.

۶. تضمین Idempotency در سه مرز Event→JourneyRun، CampaignExecution→Notification Delivery و Provider Callback.

۷. افزودن Integration و E2E برای زنجیرهٔ زیر:

```text
Customer Event
→ Trigger Match
→ Journey Run
→ Notification Step
→ Outbox
→ Notification Delivery
→ Provider
→ Delivery Callback
→ MarketingIntel Delivery = Delivered
```

## وضعیت نهایی

`MarketingIntel = NOT READY`

بخش‌های Dashboard، Segment، Journey دستی، Campaign Lifecycle، Assignment، Execution و ثبت Delivery داخلی سالم‌اند. اما قابلیت بیزینسی «Trigger/Journey تا تحویل واقعی پیام» به تغییر در کد Production نیاز دارد و با Fixture یا تنظیم محیط قابل سبزشدن نیست.

</div>
