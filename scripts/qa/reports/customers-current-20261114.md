# بررسی دوباره Customers — ۲۴ آبان ۱۴۰۵

<div dir="rtl" align="right">

## مبنا

- شاخهٔ بک‌اند `develop-test`، Commit `2faa944d`؛ API و پایگاه‌دادهٔ محلی QA، بدون تغییر کد Production.
- دو حساب و دو Customer مستقل از Fixture با پیشوند `QA-20261111141358` استفاده شدند. تست‌ها از توکن واقعی هر حساب به‌طور جداگانه استفاده کردند.

## تست‌های خودکار نسخهٔ فعلی

| لایه | نتیجه |
|---|---|
| Architecture | ۲۷ پاس |
| Contract | ۱۷ پاس، **۱ شکست** |
| Integration | ۷ پاس |
| Unit | ۶۸ پاس |
| مجموع | **۱۱۹ پاس، ۱ شکست از ۱۲۰** |

شکست: `CategoryAdministrationPreservesIdentityAndOrderingFields` در `ApiContractTests.cs:147` انتظار `SortOrder` در `CustomerCategoryItemResponse` دارد، اما پاسخ فعلی فقط `Id`، `Name`، `Slug`، `IsActive` و `Color` دارد. مدل Domain و درخواست Create/Update دارای `SortOrder` هستند؛ فهرست Category آن را در DTO برنمی‌گرداند. برای رفع، قرارداد مورد انتظار را تأیید و سپس DTO و mapping فهرست یا انتظار تست را هماهنگ کنید؛ حذف کورکورانهٔ assertion مجاز نیست.

## جداسازی دو مشتری در API واقعی

| آزمون با توکن Customer A و B | نتیجه |
|---|---|
| `GET /v1/me/customers` | HTTP 200؛ فقط Customer خود کاربر در پاسخ دیده شد |
| `GET /v1/me/customers/{ownId}/stores` | HTTP 200؛ Store خود کاربر دیده شد |
| `GET /v1/customers/{ownId}/stores/{ownStoreId}/orderable-branches` | HTTP 200؛ Branch مرتبط با Store برگشت |
| Store، Financial Access، Orderable Branches و Discount Audience مربوط به Customer دیگر | HTTP 404 در هر دو جهت؛ دسترسی رد شد |
| `GET /v1/customers/{otherId}` و `GET /v1/stores/{otherStoreId}` | HTTP 403 در هر دو جهت |
| `POST /v1/customers/by-ids` با شناسهٔ Customer دیگر | **HTTP 200 و نام و شناسهٔ Customer دیگر در پاسخ**؛ شکست جداسازی |
| `GET /v1/customers/search` | **HTTP 200 و نام/شناسهٔ Customerهای دیگر در پاسخ**؛ شکست جداسازی |
| Categoryهای Customer/Store دیگر | ابتدا پاسخ خالی بود. سپس دو Category مستقل QA به Customer و Store دیگر اختصاص داده شد؛ توکن Customer A هر دو Category مشتری/فروشگاه B را با HTTP 200 دید؛ **شکست جداسازی** |

## علت فنی قابل‌مشاهده

- `GetCustomersByIds` تنها `.RequireAuthorization()` دارد و Query Handler فقط `Id IN @Ids` را بررسی می‌کند؛ Scope کاربر یا Permission مدیریتی در آن دیده نمی‌شود.
- `SearchCustomers` نیز تنها `.RequireAuthorization()` دارد. Handler `UserId` را از درخواست دریافت می‌کند، اما SQL جست‌وجو آن را در شرط دسترسی استفاده نمی‌کند و میان همهٔ Customerهای فعال جست‌وجو می‌کند.
- `GET /customers/{customerId}/categories` و `GET /stores/{storeId}/categories` مجوز عمومی `customer-profile:read` دارند، اما در Endpoint شناسهٔ User با Customer/Store درخواستی تطبیق داده نمی‌شود. آزمون دادهٔ غیرخالی، افشای Categoryهای Customer و Store دیگر را تأیید کرد.
- مسیرهای `me/customers` و `orderable-branches` Scope کاربر را اعمال می‌کنند و در این دادهٔ QA رفتار مورد انتظار داشتند.

## اقدام لازم در کد Production برای Cursor

1. قرارداد `SortOrder` فهرست دسته‌بندی مشتری را تعیین و DTO، نگاشت و تست Contract را یکسان کنید.
2. برای `customers/by-ids` و `customers/search`، مخاطب مجاز را مشخص کنید. اگر برای سرویس‌های داخلی/ادمین به جست‌وجوی سراسری نیاز است، آن را از مسیر Customer با Policy و Scope مستقل جدا کنید. Customer عادی نباید بتواند نام و شناسهٔ Customer دیگر را بخواند.
3. فهرست Endpointهای Customers با مجوز صرفاً `RequireAuthorization()` و Endpointهای `CustomerProfileRead` را از نظر Scope بازبینی کنید؛ دو endpoint Category اختصاص‌یافته همین حالا با دادهٔ غیرخالی آزمون شدند و Scope را نقض کردند.
4. تست خودکار دو کاربر/دو Customer با دادهٔ غیرخالی برای هر Endpoint اضافه کنید. موفقیت‌های ۲۰۰ باید فقط دادهٔ مجاز را برگردانند؛ درخواست Customer دیگر باید ۴۰۳/۴۰۴ یا خروجی خالی مجاز داشته باشد.

## وضعیت

**Customers سبز نیست.** یک شکست Contract، دو مسیر افشای نام/شناسهٔ Customer دیگر و دو مسیر افشای Categoryهای Customer/Store دیگر به‌طور تازه بازتولید شدند. دادهٔ Categoryهای QA در `customers-isolation-qa-fixture-20261114.json` ثبت شده است. تمام Endpointها با دادهٔ غیرخالی آزموده نشده‌اند، بنابراین ادعای پوشش کامل جداسازی نداریم.

</div>
