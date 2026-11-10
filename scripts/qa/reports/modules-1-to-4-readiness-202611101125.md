# گزارش تست ماژول‌های ۱ تا ۴

<div dir="rtl">

## نسخه و محیط

- Branch: `test-develop`
- Commit: `71b0aec1`
- API: `http://localhost:5000`
- محیط: QA/Development
- پایگاه‌داده: `OrderProDb` غیرProduction

## خلاصه

| شماره | ماژول | تست خودکار | تست QA | وضعیت کلی |
|---:|---|---|---|---|
| 1 | Identity | 4 پروژه Pass | Login، Invalid Login، Health و شواهد OTP قبلی Pass | 🟢 READY |
| 2 | Customers | 4 پروژه Pass | Customer، Store، Branch، Credit و Isolation Pass | 🟢 READY |
| 3 | Catalog | 4 پروژه Pass | بیشتر مسیرها Pass؛ دو HTTP 500 و Cart dependency باقی است | 🟡 NOT READY |
| 4 | Pricing | 4 پروژه Pass | Capabilities و Offer Pass؛ Checkout/Payment کامل نیست | 🟡 NOT READY |

## جزئیات

### ۱. Identity

- Architecture، Contract، Integration و Unit: همگی Pass
- Login معتبر: HTTP 200
- Login نامعتبر: HTTP 400 با `Identity.InvalidCredentials`
- `/health`: HTTP 200 و `Healthy`
- شواهد قبلی Stage برای Refresh، Logout، Device، Role/Scope و OTP ثبت شده است.

نتیجه: **READY برای سناریوهای احراز هویت QA**.

### ۲. Customers

- `/v1/me/customers`: HTTP 200
- Store مشتری: HTTP 200
- Branch قابل سفارش: HTTP 200
- Credit Account خود مشتری: HTTP 200
- دسترسی به Customer دیگر: HTTP 403
- هر چهار لایهٔ تست خودکار: Pass

نتیجه: **READY در QA**.

### ۳. Catalog

- تست‌های خودکار: Architecture، Contract، Integration و Unit همگی Pass
- Capabilities: HTTP 200
- Product با Customer/Store: HTTP 200
- Search: HTTP 200
- Lookup: HTTP 200
- Barcode با Context: HTTP 200
- Product غیرفعال در Search: حذف‌شده
- Product غیرفعال در Cart: HTTP 400 با `Carts.OfferUnavailable`
- Import معتبر: HTTP 204
- Import نامعتبر: HTTP 400 با `Products.ImportRejected`
- Export با Admin معتبر: HTTP 200

مشکلات:

- Product detail بدون `customerId/storeId`: HTTP 500
- Barcode Search بدون `customerId/storeId`: HTTP 500
- افزودن Product فعال به Cart: HTTP 500

نتیجه: **NOT READY** تا رفع خطای Context و خطای Ordering/Inventory در Cart.

### ۴. Pricing

- تست‌های خودکار: Architecture، Contract، Integration و Unit همگی Pass
- Pricing capabilities: HTTP 200
- Product offer resolve: HTTP 200
- قیمت Vendor و تخفیف QA قابل مشاهده است.
- تست RowVersion قدیمی: HTTP 409 با `VendorPrices.ConcurrencyConflict`
- History تغییر قیمت: رویدادهای `created` و `updated`

مشکلات:

- Race هم‌زمان واقعی هنوز اجرا نشده.
- اختلاف گردکردن مالیات بین دو مسیر وجود دارد.
- Checkout به‌دلیل خطای افزودن Product به Cart کامل نشد.
- Invoice و Payment Sandbox برای تطبیق نهایی فراهم نیست.

نتیجه: **NOT READY** برای مسیر کامل مالی/سفارش.

## نتیجهٔ نهایی

از چهار ماژول اول:

- **Identity و Customers سبز هستند.**
- **Catalog و Pricing هنوز کاملاً سبز نیستند.**

موانع اصلی ادامهٔ کار:

1. رفع HTTP 500 در Product detail و Barcode بدون Context.
2. رفع HTTP 500 در افزودن Product فعال به Cart.
3. اجرای Checkout و ایجاد Invoice.
4. اجرای Payment Sandbox و تطبیق Payment با Invoice/Ledger.
5. اجرای Race واقعی برای Pricing.

</div>
