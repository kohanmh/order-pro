<div dir="rtl" align="right">

# گزارش اجرای تازه Driver، Delivery و Return

تاریخ اجرا: ۱۴۰۵/۰۸/۲۴ (2026-11-15)، محیط Local/QA  
شاخه: `develop-test`  
کامیت: `2faa944d`  
محدوده: فقط اجرای QA و ساخت داده آزمایشی؛ هیچ کد Production تغییر نکرد.

## داده مستقل استفاده‌شده

| موجودیت | شناسه |
|---|---|
| Driver | `ccd3f3ec-7bac-41ca-874d-d39bb17218e7` |
| Order | `772f2a50-b125-4120-a439-7f0fd2586662` |
| Order Line | `edf76d11-b5b5-4d3c-84ac-30e391b531ef` |
| Vendor Order | `9842c27a-9cb1-4d6a-830e-5ff1e8d3904a` |
| Delivery Route | `49605249-218e-4e22-acd8-66183632dc1b` |
| Route Stop | `775a961e-587d-4b08-b515-93d6bef95256` |
| Return | `5203f133-4f4f-47ab-9cdf-2f61c87e9e76` |

## نتایج واقعی

| سناریو | نتیجه | مدرک |
|---|---|---|
| ورود Driver | Pass | Login با Client `driver` و HTTP 200 |
| دسترسی به Route | Pass | Route جدید در `GET /v1/driver/routes/` مشاهده شد |
| تأیید Vendor Order | Pass | وضعیت از `Pending` به `Approved` رسید |
| ساخت Route و Stop | Pass | Route=`Planned` و Stop=`Pending` |
| Dispatch | Pass | `POST /v1/driver/routes/{id}/dispatch` با HTTP 200 |
| اعتبارسنجی Proof نامعتبر | Pass | کلید خارج از پیشوند مجاز با `Proofs.InvalidStoredName` و HTTP 400 رد شد |
| جلوگیری از تحویل بدون Proof | Pass | پاسخ `Routing.RecipientAndProofRequired` با HTTP 400 |
| تحویل کامل Stop | Pass | `POST /v1/driver/routes/stops/{id}/deliver` با HTTP 200؛ Stop=`Delivered` |
| GPS و گیرنده | Pass | مختصات و نام/تلفن گیرنده روی Stop ثبت شد |
| همگام‌سازی Order پس از تحویل | **Fail** | با وجود `Stop=Delivered`، وضعیت Order همچنان `Approved` باقی ماند |
| Return بلافاصله پس از تحویل Stop | **Fail** | HTTP 400، خطای `Returns.RequiresDeliveredOrder`، Trace=`00-2c1505aabb6be19663cc57f6f2c1d10d-a83c311cdd5bc23c-00` |
| انتقال دستی Order به Shipped | Pass | `POST /v1/orders/transition` با HTTP 200 |
| انتقال دستی Order به Delivered | Pass | `POST /v1/orders/transition` با HTTP 200 |
| ایجاد Return پس از Delivered واقعی Order | Pass | HTTP 200؛ Return=`requested` |
| Idempotency درخواست Return | Pass | اجرای مجدد همان کلید، همان Return و `isReplay=true` |

## علت قطعی

`CompleteDriverRouteStopCommandHandler` و `CompleteRouteStopExecutor` فقط `DeliveryRoute`، `RouteStop` و `RoutingOperation` را تغییر می‌دهند. این مسیر:

- Order را بارگذاری نمی‌کند؛
- Order را به `Shipped` یا `Delivered` انتقال نمی‌دهد؛
- Shipment را تحویل‌شده نمی‌کند؛
- Order Status History ثبت نمی‌کند.

در مقابل، `CreateReturnCommandHandler` فقط زمانی Return می‌سازد که وضعیت خود Order دقیقاً `Delivered` باشد. بنابراین خروجی دو مسیر با هم سازگار نیست:

```text
Driver Deliver → RouteStop=Delivered
                         ✖ Order همچنان Approved
Return → Order باید Delivered باشد
```

این مشکل با Fixture جدید نیز تکرار شد و کمبود داده یا Token نیست.

## تست‌های خودکار Ordering در نسخه فعلی

| لایه | نتیجه |
|---|---:|
| Unit | ۲۲۷ Pass، ۴ Fail از ۲۳۱ |
| Contract | ۲۱ Pass، ۱ Fail از ۲۲ |
| Integration | ۸۶ Pass، ۱ Fail از ۸۷ |
| Architecture | ۲۷ Pass، صفر Fail |
| مجموع | ۳۶۱ Pass، ۶ Fail از ۳۶۷ |

شکست‌های موجود Ordering مستقل از سناریوی Delivery/Return هستند، اما Regression کلی ماژول را قرمز نگه می‌دارند.

## تغییر Production لازم

Cursor باید یک جریان واحد و تراکنشی/پیام‌محور برای نتیجه تحویل پیاده‌سازی کند. معیار رفتاری لازم:

1. تحویل Stop معتبر، Shipment و اقلام Shipment را به وضعیت مناسب منتقل کند.
2. اگر همه اقلام/Shipmentهای Order تحویل شدند، Order به `Delivered` برسد.
3. در تحویل ناقص، Order به `PartiallyDelivered` برسد و مقادیر delivered/short/damaged ثبت شوند.
4. `OrderStatusHistory` با Actor، زمان و Idempotency Key ثبت شود.
5. تکرار درخواست تحویل، تغییر وضعیت یا رکورد تکراری نسازد.
6. شکست هر بخش، وضعیت‌های Stop/Shipment/Order را ناسازگار باقی نگذارد.
7. بعد از `Order=Delivered`، Return بدون انتقال دستی Admin قابل ثبت باشد.
8. تست Integration مستقل برای زنجیره زیر اضافه شود:

```text
Route Dispatch
→ Driver Deliver
→ RouteStop Delivered
→ Shipment Delivered
→ Order Delivered
→ Return Requested
```

## وضعیت نهایی

- Route و Dispatch: سبز
- تحویل Stop، Proof reference، GPS و Recipient: سبز
- Return Domain و Idempotency: سبز، مشروط به `Order=Delivered`
- اتصال Driver Delivery به Shipment/Order: قرمز
- جریان طبیعی Delivery تا Return بدون دخالت Admin: قرمز
- وضعیت کلی Driver/Delivery: `NOT READY`

</div>
