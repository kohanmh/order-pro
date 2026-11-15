# گزارش اجرای واقعی خرید در UI مشتری — ۲۰ آبان ۱۴۰۵

<div dir="rtl" align="right">

## مبنا

- Backend: `develop-test`، Commit `2faa944d`؛ Frontend: `front-test`، Commit `138083bb`.
- API محلی روی `localhost:5000` و Customer Web روی `localhost:8081`؛ دادهٔ QA با پیشوند `QA-20261111141358` در دیتابیس غیرProduction.
- مرورگر Chromium با توکن Customer واقعی QA و API واقعی؛ هیچ درخواست خرید Mock نشده است.

## مسیر اجرا و نتیجه

| گام | نتیجه |
|---|---|
| ورود/بازیابی Session مشتری | `identity/session` و `me/customers` هر دو HTTP 200 |
| صفحهٔ اصلی فروشگاه | فروشگاه نمایش داده شد، ولی `GET /v1/stores/{storeId}/vendors` و `GET /v1/catalog/categories/all` هر دو HTTP 403؛ بخش‌هایی از خانه خالی بودند |
| صفحهٔ جزئیات محصول | `GET /v1/catalog/products/{id}` با Context، HTTP 200؛ نام، قیمت و تخفیف نمایش داده شد |
| موجودی در صفحهٔ محصول | `GET /v1/inventory/products/{id}/availability?storeId=...`، HTTP 200 با `available=0` و `warehouseCount=0`؛ UI محصول را «ناموجود» اعلام کرد |
| افزودن کالا به سبد از UI محصول | به علت ناموجود نشان دادن محصول، در این مسیر انجام نشد؛ این گام **Fail/Blocked** است |
| سبد موجود QA | با یک قلم که قبلاً از API به سبد افزوده شده بود، UI سبد HTTP 200 و قیمت ۹۰٬۰۰۰ تومان را نشان داد |
| ویرایش سبد و پیش‌فاکتور | ناوبری UI، دریافت تخفیف و دو درخواست Checkout Preview همگی HTTP 200؛ پایه ۱٬۰۰۰٬۰۰۰ ریال، تخفیف ۱۰۰٬۰۰۰ ریال |
| تأیید Checkout در UI | `POST /v1/ordering/carts/{id}/checkout`، HTTP 200؛ سفارش `519272f0-9ed4-4ed2-a853-21f8894f7897` ساخته شد |
| بررسی وضعیت سفارش | UI سفارش را در فهرست نشان داد؛ خواندن مجدد API وضعیت `Approved` را تأیید کرد |

## علت فنی قابل‌بررسی

1. endpoint شعبه‌های فروشگاه `GET /v1/stores/{storeId}/vendor-branches` برای توکن Customer HTTP 403 دارد؛ کد endpoint به `customers-read` نیاز دارد.
2. کلاینت Inventory برای محاسبهٔ موجودی Store همان endpoint را با Bearer مشتری فراخوانی می‌کند. هنگام دریافت پاسخ غیرموفق، به‌جای خطای دسترسی، لیست شعبهٔ خالی برمی‌گرداند. سپس Availability پاسخ صفر با HTTP 200 می‌سازد.
3. آزمون تشخیصی با `vendorBranchId` صریح برای همین Product و Store، `available=97` و `warehouseCount=2` برگرداند. بنابراین دادهٔ Stock وجود دارد؛ مسیر کشف شعبه با توکن Customer شکست می‌خورد.
4. دو endpoint دیگر صفحهٔ خانه نیز به Permission مدیریتی نیاز دارند: `catalog/categories/all` به `categories-read` و `stores/{id}/vendors` به `customers-read`. UI مشتری آن‌ها را فراخوانی می‌کند و HTTP 403 می‌گیرد.

## اقدام لازم در کد Production برای Cursor

- قرارداد خواندن شعبه‌های مرتبط با Store را برای Customer مجاز و Scope شده تعریف کنید، یا مسیر داخلی قابل‌اعتماد برای Inventory فراهم کنید. دسترسی عمومی به `customers-read` مدیریتی به Customer ندهید.
- در کلاینت Inventory، پاسخ 403/5xx سرویس Customers را به «موجودی صفر» تبدیل نکنید؛ خطای وابستگی را آشکار و قابل ردیابی برگردانید.
- برای صفحهٔ خانه، endpointهای مناسب Customer برای دسته‌بندی‌ها و فروشندگان را استفاده یا ارائه کنید و مجوز آن‌ها را با نقش مشتری هماهنگ کنید. مجوزهای مدیریتی را به Customer اضافه نکنید.
- پس از اصلاح، با Customer و Store QA از صفحهٔ خانه محصول را پیدا کنید، از صفحهٔ محصول به سبد اضافه کنید، Preview بگیرید، Checkout کنید و Order را در API/DB تأیید کنید. درخواست بدون Context، محصول ناموجود، Customer دیگر و نبود Permission را نیز به‌صورت منفی بسنجید.

## نتیجه

**مسیر سبد موجود → Checkout → Order در UI پاس شد. مسیر کامل Home/Product → Add to Cart → Checkout پاس نشده است.** بنابراین Catalog در تجربهٔ خرید مشتری هنوز سبز کامل نیست، هرچند ۱۰۰ تست خودکار Catalog پاس‌اند و API مستقیم افزودن به سبد موفق است.

</div>
