# گزارش آمادگی Driver و Delivery

تاریخ اجرا: 2026-11-10 12:40 به وقت تهران  
محیط: Local QA/Development (`http://localhost:5000`)  
Branch: `test-develop`  
Commit: `e8151b68`  
محدوده: فقط داده و تست QA؛ هیچ فایل Production تغییر نکرد.

## داده‌های QA استفاده‌شده

| Entity | شناسه |
|---|---|
| Driver User | `7abb0eb6-18df-43c7-9b10-c069d5981ad6` |
| Route | `d7b3cc3c-e7bb-4447-9b5e-4f7802947dd4` |
| Route Stop | `d5893cbb-4f5a-403a-aaae-a68bfdb16e8e` |
| Order | `ce561eb9-bd6c-4e77-8656-8d942628b013` |

## نتایج اجرا

| سناریو | نتیجه | مدرک / توضیح |
|---|---|---|
| دریافت Route توسط Driver | PASS | `GET /v1/driver/routes/` با HTTP 200؛ Route و Stop QA برگشت داده شد. |
| دریافت جزئیات Stop | PASS | `GET /v1/driver/routes/stops/{id}` با HTTP 200 و RowVersion معتبر. |
| Dispatch Route | PASS | `POST /v1/driver/routes/{id}/dispatch` با HTTP 200؛ وضعیت `Dispatched`. |
| تحویل کامل | PASS | `POST /v1/driver/routes/stops/{id}/deliver` با HTTP 200؛ وضعیت `Delivered`. |
| همگام‌سازی وضعیت Order با تحویل | FAIL/ناقص | پس از تحویل Stop، `GET /v1/orders/{id}` همچنان `Approved` است و endpoint تحویل هیچ Fulfillment/Order transition ثبت نمی‌کند. |
| GPS تحویل | PASS | مختصات `35.6892, 51.389` در پاسخ و داده Stop ثبت شد. |
| Proof عکس و امضا به‌عنوان Reference | PASS | هر دو Object Key معتبر در Stop ذخیره شدند. |
| Idempotency تحویل تکراری | PASS | ارسال مجدد همان Idempotency Key با HTTP 200 و بدون ایجاد Stop جدید. |
| جلوگیری از انتقال Stop تحویل‌شده به No-show | PASS | پاسخ HTTP 400 با خطای `Routing.StopNotPending`. |
| Upload واقعی Object Storage | BLOCKED | HTTP 404 با `Proofs.StoreUnavailable`: ذخیره‌ساز Proof در QA پیکربندی نشده است. |
| تحویل ناقص / اقلام تحویل‌نشده | NOT RUN | Endpoint Driver فعلی فقط outcome کلی Stop را می‌پذیرد و تعداد تحویل‌شده/تحویل‌نشده را دریافت نمی‌کند. نیاز به OrderLine/Shipment workflow دارد. |
| No-show واقعی | NOT RUN | برای اجرای مستقل به یک Order و Route Stop دوم نیاز است؛ ساخت Order دوم در QA با HTTP 500 در افزودن Product به Cart متوقف شد. |
| Return راننده | NOT RUN | بدون OrderLine و Stop دوم، مسیر Return واقعی قابل اجرا نبود. |
| اصلاح موجودی بعد Return | NOT RUN | وابسته به Return واقعی و Inventory transaction است. |
| Offline Driver Sync | NOT RUN | در Backend endpoint مستقل Driver Sync پیدا نشد؛ فقط تست محلی Operation Store/صف وجود دارد. |

## تست‌های خودکار مرتبط

تست‌های Ordering با اجرای مستقیم DLL (به‌علت مشکل Runner استاندارد) اجرا شدند:

- Unit: 211 Pass
- Contract: 20 Pass
- Integration: 83 Pass
- Architecture: 27 Pass
- مجموع: 341 Pass، بدون Fail

## وضعیت نهایی

وضعیت ماژول: `NOT READY`

مسیر پایه Route → Dispatch → تحویل کامل، GPS، Proof Reference و Idempotency در QA سبز شد؛ اما Proof Storage واقعی، تحویل ناقص، No-show مستقل، Return، اصلاح موجودی و Offline Sync واقعی هنوز اثبات نشده‌اند.

## مواردی که بدون تغییر Production انجام شد

1. کاربر Driver QA و نقش راننده بررسی/تکمیل شد.
2. Order، Vendor Order، Route و Route Stop معتبر QA ایجاد شد.
3. Route به Driver واقعی QA تخصیص داده شد.
4. Dispatch، Delivery، GPS و Idempotency اجرا و نتیجه ثبت شد.
5. تست Upload به Object Storage اجرا و نبود تنظیمات Provider ثبت شد.
6. تلاش ساخت Order دوم و علت توقف آن ثبت شد.

## شواهد مهم برای اصلاح Production

- Stop با موفقیت `Delivered` شد، اما Order مربوطه همچنان `Approved` باقی ماند.
- `CompleteDriverRouteStopExecutor` فقط RouteStop را تغییر می‌دهد؛ در همان تراکنش OrderLine، Shipment، Inventory و Order status به‌روزرسانی نمی‌شوند.
- `UploadProofOfDelivery` با `Proofs.StoreUnavailable` برگشت؛ محیط Local مقدار `Ordering:Proofs:StorageRoot` ندارد.

