<div dir="rtl" align="right">

# بازآزمایی Engagement — ۱۵ نوامبر ۲۰۲۶

مبنا: شاخهٔ `develop-test`، کامیت `2faa944d`، API و پایگاه‌دادهٔ محلی QA. کد Production تغییر نکرد.

## تست‌های خودکار

| لایه | پاس | شکست |
|---|---:|---:|
| Architecture | ۲۷ | ۰ |
| Contract | ۳ | ۰ |
| Integration | ۲ | ۰ |
| Unit | ۴۵ | ۰ |
| **مجموع** | **۷۷** | **۰** |

## Quota هم‌زمان

Promotion تازهٔ QA با سقف یک استفاده ساخته شد. اجرای نخست به‌دلیل ناقص‌بودن Fixture درخواست (`CustomerId` بدون `OrderId`) برای هر دو مشتری HTTP 400 داد و رزروی ثبت نکرد. درخواست اصلاح شد و با دو حساب Customer و دو شناسهٔ Order مجزا، هم‌زمان تکرار شد: یکی HTTP 200 و دیگری HTTP 409 با `Promotions.ConcurrencyConflict`. شمارندهٔ `reservedUses=1` و `committedUses=0` بود؛ پس از Release به `reservedUses=0` برگشت. این نتیجه برای رقابت در API رزرو Promotion **پاس** است و به‌تنهایی رقابت دو Checkout کامل را اثبات نمی‌کند. [مدرک](engagement-quota-race-20261115.json)

## تخفیف تا Invoice و Notification

اجرای نخست با Fixture قدیمی در ایجاد Cart متوقف شد: HTTP 400، کد `Ordering.CustomerFactsFailed`. فراخوانی مستقیم `discount-audience` برای همان Customer، HTTP 404 با `Customers.NotFound` داد. بنابراین دادهٔ قدیمی معتبر نبود.

Fixture تازهٔ QA با شناسهٔ `QA-20261115055416` ساخته شد. اسکریپت Seed شش خطای مستقل داشت: سه Role ID قدیمی، دو دسترسی `customer-me` و Cart کاربر تازه. برای این آزمایش، کاربر QA دارای نقش معتبر قبلی به Customer و Store تازه دسترسی گرفت؛ درخواست `discount-audience` سپس HTTP 200 داد. خطاهای Seed هنوز باید جداگانه اصلاح شوند.

مسیر تازهٔ Add Product → Cart → Checkout Preview → Order اجرا شد و Order به `Approved` رسید. مبلغ پایهٔ قلم Invoice برابر ۱٬۰۰۰٬۰۰۰، تخفیف قلم برابر ۱۰۰٬۰۰۰ و مبلغ نهایی Order و Invoice هر دو ۹۰۰٬۰۰۰ است. Invoice به همان Order متصل است. بنابراین **اثر تخفیف تا Invoice پاس شد**. [مدرک مسیر سفارش](engagement-discount-order-attempt-20261115.json) و [جزئیات Invoice](engagement-invoice-detail-20261115.json).

برای همان Order یک Delivery پیامک در Notification ساخته شد، اما وضعیت آن `Failed` است. Provider با نام `GhasedakSmsSender` پاسخ HTTP 404 داد؛ تحویل پیام و Callback اثبات نشد. [مدرک Notification](engagement-notification-deliveries-20261115.json). رفع نشانی/تنظیمات Provider در QA و اجرای دوبارهٔ ارسال و Callback لازم است. این خطا را نمی‌توان با پاس‌شدن ثبت رکورد Notification سبز اعلام کرد.

**وضعیت کلی Engagement: هنوز تأیید نهایی نشده (`NOT READY`).** Quota هم‌زمان در API و اثر تخفیف تا Invoice پاس شد؛ تحویل واقعی Notification، Callback و اصلاح شش خطای Seed باز است.

</div>
