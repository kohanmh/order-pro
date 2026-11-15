<div dir="rtl" align="right">

# گزارش آمادگی سفارش آنلاین FieldSales

## نسخه بررسی‌شده

- فرانت‌اند: شاخه `front-test`، کامیت `138083bb`
- بک‌اند: شاخه `develop-test`، کامیت `2faa944d`
- زمان بررسی: `2026-11-15 10:17` به وقت تهران
- محدودیت: هیچ فایل Production تغییر داده نشد.

## نتیجه اجرا

| بخش | نتیجه |
|---|---:|
| Unit بک‌اند FieldSales | ۱۸۳ Pass، صفر Fail |
| Contract بک‌اند FieldSales | ۵ Pass، صفر Fail |
| Integration بک‌اند FieldSales | ۲ Pass، صفر Fail |
| Architecture بک‌اند FieldSales | ۲۷ Pass، صفر Fail |
| مجموع FieldSales بک‌اند | ۲۱۷ Pass، صفر Fail |
| تست‌های Contract فرانت‌اند | ۳۸۹ Pass، صفر Fail، ۲ Skip از ۳۹۱ |
| TypeScript فرانت‌اند | Pass |
| سفارش آنلاین اپ فروشنده تا Checkout | Fail / کامل پیاده‌سازی نشده |

## اصلاح گزارش قدیمی

ادعای قبلی مبنی بر اینکه اپ فروشنده `storeId` را هنگام ساخت Cart ارسال نمی‌کند، در نسخه فعلی صحیح نیست. فایل `apps/sales/features/visits/visit-order-panel.tsx` در درخواست ایجاد Cart هر سه مقدار `customerId`، `storeId` و `idempotencyKey` را ارسال می‌کند.

## موانع واقعی فعلی

### ۱. نشست امن Visit/Store در اپ فروشنده برقرار نمی‌شود

بک‌اند برای سفارش ویزیتور قرارداد `X-OrderPro-Visitor-Session` دارد. این نشست باید با درخواست زیر ایجاد شود:

`POST /v1/fieldsales/visits/{visitId}/store-session`

اپ Customer در حالت Visitor این جریان را اجرا می‌کند، اما اپ مستقل Sales آن را اجرا نمی‌کند. در نتیجه:

- `VisitOrderPanel` مقدار `visitId` دریافت نمی‌کند؛
- Endpoint ساخت Store Session فراخوانی نمی‌شود؛
- Header بالا همراه درخواست‌های Catalog، Pricing، Cart و Checkout ارسال نمی‌شود؛
- بک‌اند نمی‌تواند سفارش را به‌صورت قابل‌اعتماد به Visit، Customer و Store همان ویزیت متصل و محدود کند.

### ۲. درخواست Checkout ناقص است

قرارداد بک‌اند برای Checkout دو Guid اجباری دارد:

- `paymentMethodId`
- `deliveryMethodId`

اپ Sales فقط `cartRowVersion` و `idempotencyKey` را می‌فرستد. بنابراین حتی پس از ایجاد Cart و افزودن کالا، Checkout معتبر و کامل تضمین نمی‌شود.

### ۳. پوشش تست فرانت برای مسیر آنلاین وجود ندارد

۳۹۱ تست فعلی فرانت همگی مسیر آنلاین زیر را به‌صورت مستقل اثبات نمی‌کنند:

`Visit → Store Session → Catalog → Cart(storeId) → Add Item → Checkout(methods) → Order(visitId)`

به همین دلیل سبزبودن تست‌های عمومی فرانت، دلیل سبزبودن این جریان خاص نیست.

## تغییرهای لازم در Production Frontend

این موارد باید در شاخه `front-test` پیاده‌سازی شوند:

1. ارسال `visit.id` به `VisitOrderPanel`.
2. ساخت Store Session هنگام ورود به سفارش ویزیت.
3. نگهداری Session Handle فقط برای همان ویزیت فعال.
4. افزودن `X-OrderPro-Visitor-Session` به همه درخواست‌های Catalog، Pricing، Cart و Checkout در آن جریان.
5. بستن Store Session هنگام خروج، تکمیل ویزیت، Logout یا انقضا.
6. دریافت روش‌های مجاز پرداخت و تحویل از Preview/Review Checkout.
7. نمایش انتخاب روش پرداخت و تحویل یا انتخاب پیش‌فرض معتبر.
8. ارسال `paymentMethodId` و `deliveryMethodId` در Checkout.
9. مدیریت انقضای Session، HTTP 403، Cart Conflict و Checkout Conflict با پیام روشن و امکان بازیابی کنترل‌شده.

## تست‌های لازم پس از اصلاح

1. تست Component برای ارسال `storeId` و `customerId` هنگام Open Cart.
2. تست Contract برای ساخت Store Session با `visitId` درست.
3. تست Contract برای ارسال Header نشست در تمام درخواست‌های وابسته.
4. تست منفی برای Customer/Store خارج از Visit و انتظار HTTP 403.
5. تست Checkout با روش پرداخت و تحویل معتبر.
6. تست Checkout بدون روش‌ها و انتظار جلوگیری در UI.
7. تست Session منقضی و بازیابی کنترل‌شده.
8. E2E واقعی از برنامه روزانه تا Order و اثبات اتصال `order.visitId`.

## وضعیت نهایی

منطق اصلی خود ماژول FieldSales در بک‌اند با ۲۱۷ تست سبز است و برنامه Visit نیز قابل استفاده است. اما مسیر **سفارش آنلاین داخل اپ مستقل فروشنده** به‌دلیل دو نقص Production Frontend بالا هنوز `NOT READY` است. برای این مشکل مشخص، مدرکی از نیاز به تغییر Production Backend پیدا نشد.

</div>
