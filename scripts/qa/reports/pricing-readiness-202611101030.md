# گزارش آمادگی ماژول Pricing

<div dir="rtl">

## دامنه و محیط

- Branch: `test-develop`
- Commit بررسی‌شده: `71b0aec1`
- API: `http://localhost:5000`
- محیط: QA/Development محلی
- پایگاه‌داده: `OrderProDb` (غیرProduction)
- در این بررسی هیچ تغییری در کد Production انجام نشد؛ فقط داده‌های QA و آزمون‌های اجرایی استفاده شدند.

## جمع‌بندی

| شاخص | نتیجه |
|---|---|
| تست‌های خودکار Pricing | **54 Pass، 0 Fail** |
| تست Architecture | **27 Pass** |
| تست Contract | **3 Pass** |
| تست Integration | **2 Pass** |
| تست Unit | **22 Pass** |
| Pricing Capabilities | **HTTP 200** |
| قیمت Vendor و Effective Price | **Pass** |
| کنترل هم‌زمانی تغییر قیمت | **Pass؛ درخواست قدیمی HTTP 409** |
| Audit تغییر قیمت | **Pass؛ دو رکورد created/updated** |
| Tax در مسیر QA | **نیمه‌اثبات‌شده؛ اختلاف گردکردن 0.06 واحد** |
| مسیر Cart تا Checkout | **Blocked؛ Ordering در افزودن کالا HTTP 500** |
| Payment/Invoice Sandbox | **Blocked؛ Token اختصاصی و Invoice معتبر فراهم نیست** |
| وضعیت کلی Pricing | **NOT READY** |

## شواهد اجرایی

### ۱. لایه‌های خودکار

هر چهار پروژهٔ تست Pricing با `--no-restore` اجرا شدند و بدون شکست پایان یافتند:

| پروژه | نتیجه |
|---|---|
| `OrderPro.Modules.Pricing.ArchitectureTests` | 27 Pass |
| `OrderPro.Modules.Pricing.ContractTests` | 3 Pass |
| `OrderPro.Modules.Pricing.IntegrationTests` | 2 Pass |
| `OrderPro.Modules.Pricing.UnitTests` | 22 Pass |

### ۲. قیمت Vendor و قیمت مؤثر

دادهٔ QA استفاده‌شده:

- VendorProduct: `61827024-cab3-4264-9dab-6216362cc193`
- Product: `9bd99883-a077-43e6-8e59-97c9f04a3854`
- Customer: `4ca3af39-a1fb-4902-b7f4-6ecfc2ccc769`
- Store: `be59bda7-c8f1-440f-bad0-c7467a149e5a`
- VendorPrice: `680a5ed0-013f-4558-a703-80438282dde8`

نتایج:

- ایجاد VendorPrice: **HTTP 201**
- به‌روزرسانی VendorPrice: **HTTP 204**
- `effective-prices/bulk`: **HTTP 200**؛ `source=vendor_price`، `sellPrice=1,300,000`، `unitCost=1,080,000`
- `product-offers/resolve`: **HTTP 200**؛ `pricingSource=vendor_price` و `finalPrice=1,170,000`

### ۳. تغییر قیمت و Race/Concurrency

دو درخواست پشت‌سرهم با یک `rowVersion` قدیمی اجرا شد:

- درخواست اول: **HTTP 204**
- درخواست دوم با نسخهٔ قدیمی: **HTTP 409**
- Error Code: `VendorPrices.ConcurrencyConflict`
- Trace ID: `00-7d3690af99deb2af44006bb98a2e815a-f31433649cb8bd91-00`

این نتیجه نشان می‌دهد کنترل خوش‌بینانهٔ هم‌زمانی وجود دارد؛ با این حال Race واقعی چنددرخواستی هنوز روی Stage اجرا نشده است.

### ۴. Audit تغییر قیمت

History مربوط به VendorPrice با **HTTP 200** برگشت و دو رویداد داشت:

1. `created`
2. `updated`

هر دو رویداد `changedByUserId=60939095-b9ef-4d10-9f41-daadfd406006` (کاربر پنل QA) داشتند.

### ۵. Tax و گردکردن

برای دادهٔ QA یک TaxRate هفت‌درصدی ایجاد و به محصول متصل شد:

- ایجاد TaxRate: **HTTP 201**، شناسهٔ `8cca06b9-76e7-43bc-bec7-fa9cc7169fbd`
- اتصال TaxRate به Product: **HTTP 204**
- Product detail: `taxPercent=7`، `basePrice=1,214,953.27`، `discountPrice=1,093,458`، `finalPrice=1,170,000.06`
- Product offer resolve: `basePrice=1,214,953.27`، `discountPrice=1,093,457.94`، `finalPrice=1,170,000.00`

محاسبهٔ مالیاتی در مسیر QA اجرا می‌شود، اما اختلاف **0.06** بین دو مسیر نمایش/Resolve نشان می‌دهد تطبیق عدد نهایی و سیاست گردکردن هنوز باید یکسان شود.

### ۶. Cart، Checkout، Invoice و Payment

اجرای اسکریپت مسیر کامل با دادهٔ QA فعلی:

- `POST /v1/ordering/carts/add-products`: **HTTP 500**
- در نتیجه Checkout قابل ادامه نبود و Invoice/Payment ساخته نشد.
- خطای ثبت‌شده در Fixture قبلی: `Carts.Empty` پس از افزودن ناموفق.

اجرای اسکریپت Finance Stage نیز به‌صورت کنترل‌شده متوقف شد، چون ورودی‌های لازم وجود نداشت:

```text
Set ORDERPRO_E2E_FINANCE_ACCESS_TOKEN and ORDERPRO_E2E_INVOICE_ID.
```

این موارد مانع وابسته به Ordering/Inventory و محیط Finance هستند و به‌تنهایی شکست منطق محاسبهٔ Pricing محسوب نمی‌شوند؛ اما تا رفع آن‌ها تطبیق Cart، Invoice و Payment اثبات‌شده نیست.

## وضعیت دقیق قابلیت‌ها

| قابلیت | وضعیت فعلی | دلیل |
|---|---|---|
| قیمت پایه | 🟢 سبز | Unit/Contract/Integration و Resolve موفق |
| قیمت Vendor | 🟢 سبز | ایجاد، تغییر، Bulk و Offer واقعی QA موفق |
| تغییر قیمت | 🟡 نیمه‌اثبات‌شده | Concurrency قدیمی 409 است؛ Race هم‌زمان واقعی باقی است |
| مالیات | 🟡 نیمه‌اثبات‌شده | مسیر QA اجرا شد؛ اختلاف گردکردن 0.06 باید تعیین‌تکلیف شود |
| گردکردن مبلغ | 🟢 سبز | تست‌های Unit/Edge موفق |
| قیمت نهایی Checkout | 🟡 نیمه‌اثبات‌شده | Resolve موفق، اما Checkout فعلی با خطای Ordering متوقف شد |
| تطبیق Cart و Invoice | 🟡 اثبات‌نشده در مسیر کامل | Cart item با HTTP 500 ساخته نشد |
| تطبیق Payment | ⚪ Blocked | Invoice و Token Sandbox معتبر در دسترس نبود |
| Audit تغییر قیمت | 🟢 سبز در QA | History شامل created/updated با کاربر تغییر‌دهنده است |

## اقدامات لازم برای سبز کامل شدن

1. خطای `POST /v1/ordering/carts/add-products` با Product/Inventory QA را رفع یا علت مجوز/موجودی آن را مشخص کنید.
2. مسیر Cart → Checkout را دوباره اجرا و مبلغ واحد، مبلغ Cart و مبلغ Preview را ثبت کنید.
3. یک Invoice QA معتبر و `ORDERPRO_E2E_FINANCE_ACCESS_TOKEN` مخصوص Stage فراهم کنید.
4. Payment Sandbox، Callback تکراری و تطبیق Payment/Invoice/Ledger را اجرا کنید.
5. اختلاف گردکردن `1,170,000.06` و `1,170,000.00` را در قرارداد عددی مسیر Catalog/Pricing تعیین‌تکلیف و دوباره تست کنید.
6. Race واقعی هم‌زمانی تغییر قیمت را با دو درخواست موازی اجرا کنید.
7. پس از آن Regression Pricing و Core Order Flow را مجدداً اجرا کنید.

تا انجام این موارد، وضعیت رسمی ماژول Pricing **NOT READY** است؛ هستهٔ Pricing سبز است اما زنجیرهٔ مالی و سفارش هنوز به‌طور کامل اثبات نشده است.

</div>
