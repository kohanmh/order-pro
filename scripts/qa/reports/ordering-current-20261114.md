# بررسی دوباره Ordering — ۲۴ آبان ۱۴۰۵

<div dir="rtl" align="right">

## مبنا

- شاخهٔ بک‌اند `develop-test`، Commit `2faa944d`؛ API محلی و دیتابیس QA غیرProduction؛ کد Production تغییر نکرد.
- دادهٔ QA تازهٔ `QA-20261114110037` و Store/Cart مستقل در `ordering-fresh-cart-fixture-20261114.json` استفاده شدند.

## تست‌های خودکار نسخهٔ فعلی

| لایه | پاس | شکست |
|---|---:|---:|
| Architecture | ۲۷ | ۰ |
| Contract | ۲۱ | ۱ |
| Integration | ۸۶ | ۱ |
| Unit | ۲۲۷ | ۴ |
| مجموع | **۳۶۱** | **۶** |

### شش شکست مشخص

1. Contract `Stock_and_permission_failures_are_not_internal_server_errors`: انتظار 403 برای `InventoryForbidden`، اما HTTP 400.
2. Integration `Forbidden_inventory_is_403_not_500`: انتظار نوع `Forbidden`، اما نوع `Problem`.
3. Unit `Add_item_forbidden_inventory_is_403_not_500`: انتظار `Forbidden`، اما `Problem`.
4. Unit `Add_products_forbidden_inventory_is_403_not_500`: همان اختلاف.
5. Unit `Add_item_without_stock_is_insufficient_stock`: انتظار `Carts.InsufficientStock`، اما `Carts.OutOfStock`.
6. Unit `Add_products_without_stock_is_insufficient_stock`: همان اختلاف.

کد فعلی `CartErrors.InventoryForbidden` را با `Error.Problem` تعریف کرده، پس پاسخ 400 می‌شود. `CartInventory` هم موجودی صفر را عمداً به `OutOfStock` و موجودی مثبت ولی کمتر از مقدار لازم را به `InsufficientStock` تبدیل می‌کند. برای دو مورد موجودی صفر باید قرارداد بیزینسی نهایی شود؛ صرف اختلاف نام کد، به‌تنهایی خرابی عملکردی را اثبات نمی‌کند. در چهار مورد Forbidden، اگر انتظار امنیتی 403 است، نوع خطا و قرارداد API باید اصلاح شود.

## بازآزمایی مسیر واقعی سفارش

- اجرای قبلی `add-products` با دادهٔ قدیمی HTTP 409 `Carts.ConcurrencyConflict` داشت. بررسی تازه نشان داد Product، Vendor و Branch آن Fixture اکنون در API مدیریتی 404 هستند؛ Manifest قدیمی دیگر برای اجرای دوباره معتبر نیست. علت تاریخی همان 409 از دادهٔ موجود قابل اثبات نیست.
- یک Store/Cart QA تازه ساخته شد. اولین `add-products` HTTP 200 داد ولی `added=[]` و `skipReason=no_vendor_product` بود؛ بنابراین HTTP 200 به‌تنهایی Pass محسوب نشد.
- Seed کامل QA تازه ۳۲ Entity ساخت، اما ۶ شکست داشت: Roleهای قدیمی Fixture برای کاربران تازه وجود نداشتند و در نتیجه Login/Cart آن کاربران کامل نشد. از Customer QA موجود با دسترسی معتبر و Product/Vendor/Branch تازه برای اجرای مسیر استفاده شد.
- پس از اتصال Branch تازه به Store و فراهم‌شدن VendorProduct/Stock، Pricing Resolve Offer معتبر داد. `add-products` پاسخ HTTP 200 با **یک Product در `added` و `skipped=[]`** داد.
- Cart مبلغ ۹۰۰٬۰۰۰ ریال، Preview همان مبلغ، Checkout HTTP 200 و Order `d304e4f6-310f-4e79-adaf-afafa72d91e2` را ثبت کرد.
- درخواست Checkout تکراری با همان Idempotency Key همان Order ID را برگرداند. Order پس از پردازش به `Approved` رسید.

## نتیجه و اقدام لازم

**مسیر پایهٔ Add → Preview → Checkout → Order در QA تازه پاس شد و HTTP 409 قبلی در این مسیر تکرار نشد.** با این حال Ordering سبز کامل نیست: ۶ تست خودکار شکست دارند، دادهٔ Seed نقش‌ها باید با وضعیت فعلی Identity سازگار شود و Race هم‌زمان و Rollback/Return کامل در این نوبت اجرا نشد.

برای Cursor: قرارداد HTTP خطای InventoryForbidden و تمایز OutOfStock/InsufficientStock را تعیین کنید؛ سپس کد و تست‌های Contract/Integration/Unit را با رفتار مورد توافق یکسان کنید. خطای 409 قبلی را با دادهٔ معتبر و دو درخواست واقعی هم‌زمان جداگانه بازتولید کنید؛ از Fixture قدیمی استفاده نکنید. برای QA: Role IDهای ثابت در `seed-qa-fixtures.ps1` را با شناسه‌های واقعی یا کشف پویا جایگزین کنید.

</div>
