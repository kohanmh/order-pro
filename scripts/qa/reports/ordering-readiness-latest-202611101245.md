# گزارش آخرین وضعیت Cart و Ordering

<div dir="rtl">

## نسخه و محیط

- Branch: `test-develop`
- Commit: `71b0aec1`
- API: `http://localhost:5000`
- محیط: QA/Development
- Database: `OrderProDb` غیرProduction

## تست‌های خودکار

هر چهار پروژهٔ زیر Pass شدند:

- Architecture
- Contract
- Integration
- Unit

## نتایج QA

### ایجاد و خواندن Cart

- خواندن Cart موجود: HTTP 200
- Cart QA با Customer/Store صحیح شناسایی شد.

### افزودن Product برای Customer

هر سه مسیر فعلی برای Customer QA شکست خوردند:

```text
POST /v1/ordering/carts/add-products → HTTP 500
POST /v1/ordering/carts/{id}/items → HTTP 500
PUT  /v1/ordering/carts/{id}/items → HTTP 500
```

Cart بعد از شکست همچنان خالی بود:

- subtotal: 0
- total: 0
- vendorBranches: خالی

### افزایش و کاهش تعداد

روی Cart QA دارای Item و با کاربر Admin:

- افزایش Quantity از 2 به 3: HTTP 200
- کاهش Quantity از 3 به 1: HTTP 200

### حذف قلم

- حذف Item معتبر با Idempotency Key معتبر: HTTP 200
- Cart پس از حذف خالی شد.

این سه عملیات در سطح API روی Cart دارای Item موفق هستند، اما مسیر Customer از مرحلهٔ افزودن Product عبور نمی‌کند.

### Checkout

در اجرای فعلی Preview Checkout با HTTP 400 متوقف شد و مسیر کامل Checkout قابل ادامه نبود.

بنابراین این موارد در نسخهٔ فعلی اثبات نشده‌اند:

- ایجاد Order
- Reservation
- Invoice
- Checkout تکراری
- Checkout هم‌زمان
- Rollback

## مشکل Pricing در Cart

Cart ایجادشده در اثر Apply تکراری Offer دارای این ناسازگاری بود:

- Quantity: 2
- Unit Price: 1,300,000
- Cart Total: 2,600,000
- DiscountMinorUnits: 0
- Applied Discount Amount: 242,991
- Final Price محاسبه‌شده: 2,339,999.63

یعنی Discount در جزئیات Item دیده می‌شود، اما در مبلغ Cart اعمال نشده است. این مورد باید بین Ordering، Pricing و Engagement اصلاح شود.

## مشکلات اصلی

### ۱. خطای HTTP 500 هنگام افزودن Product

بررسی کن:

1. ProductId و VendorProductId درست استفاده شوند.
2. Customer به Store و Branch متصل باشد.
3. VendorProduct به VendorBranch متصل باشد.
4. Warehouse و Stock معتبر باشد.
5. Inventory برای Customer قابل دسترسی باشد.
6. خطای Inventory یا Pricing به 500 عمومی تبدیل نشود.
7. Cart متعلق به User/Customer صحیح باشد.
8. Token و ClientId اشتباه باعث شکست داخلی نشود.

رفتار صحیح:

- موفقیت: HTTP 200 و ایجاد Cart Line
- کمبود موجودی: Error Code مشخص
- عدم مجوز: HTTP 403
- دادهٔ نامعتبر: HTTP 400
- هیچ خطای دامنه‌ای نباید HTTP 500 عمومی شود.

### ۲. ناسازگاری User و Customer در Cart

Cart ایجادشده از طریق SalesAi برای همان Customer، به User دیگری وابسته بود و در Cart فهرست Customer اصلی دیده نمی‌شد.

بررسی کن:

- Cart باید با Customer و User صحیح Resolve شود.
- Apply Offer نباید Cart متعلق به Actor Admin بسازد.
- Customer واقعی باید همان Cart را ببیند.
- Cart Lookup بر اساس User و Customer باید قرارداد مشخص داشته باشد.

### ۳. Discount در Cart

Applied Discount در Item ثبت شده، ولی `discountMinorUnits` در Cart صفر است.

باید:

- Discount در Line و Cart هر دو ثبت شود.
- Total قابل پرداخت پس از Discount محاسبه شود.
- Cart، Checkout و Invoice یک مبلغ داشته باشند.
- Apply مجدد باعث Discount تکراری نشود.

### ۴. Checkout هم‌زمان

برای دو درخواست Checkout با یک `CartRowVersion` و دو Idempotency Key تست موازی اضافه کن.

معیار قبولی:

- فقط یک Order ایجاد شود.
- درخواست دوم HTTP 409 یا Replay کنترل‌شده بگیرد.
- Reservation دوباره ایجاد نشود.
- Invoice تکراری ایجاد نشود.

### ۵. Rollback

در خطای Payment، Inventory یا Event Bus بررسی کن:

- Reservation آزاد شود.
- Cart در وضعیت قابل Retry بماند.
- Order ناقص باقی نماند.
- Invoice اشتباه ایجاد نشود.
- Discount و Quota آزاد شوند.

### ۶. تحویل و مرجوعی جزئی

این سناریوها هنوز E2E نشده‌اند:

- تحویل ناقص
- اقلام تحویل‌نشده
- مرجوعی جزئی
- اصلاح موجودی بعد از Return

برای آن‌ها دادهٔ Route، Shipment، Driver و Order معتبر QA بساز و مسیر واقعی را اجرا کن.

## تست‌های لازم برای Cursor

تست‌های زیر را اضافه یا تکمیل کن:

- Create Cart E2E
- Add Product E2E
- Increase Quantity E2E
- Decrease Quantity E2E
- Remove Item E2E
- Checkout Preview E2E
- Checkout E2E
- Checkout Idempotency
- Checkout Concurrency
- Price Change Before Checkout
- Reservation Commit/Release
- Order Rollback
- Partial Delivery
- Partial Return
- Cart/Invoice Reconciliation
- Security/Customer Isolation

## نتیجهٔ نهایی

هستهٔ خودکار Ordering سبز است و افزایش، کاهش و حذف روی Cart دارای Item موفق هستند؛ اما مسیر اصلی Customer به‌دلیل HTTP 500 در افزودن Product و HTTP 400 در Checkout آماده نیست.

وضعیت کلی Cart و Ordering: **NOT READY**

</div>
