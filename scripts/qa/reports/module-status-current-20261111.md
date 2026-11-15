# وضعیت ماژول‌های OrderPro بر اساس اجرای تازه — ۲۰ آبان ۱۴۰۵

<div dir="rtl" align="right">

## مبنا و معنی وضعیت

- بک‌اند: `develop-test`، Commit `2faa944d`. فرانت‌اند: `front-test`، Commit `138083bb`.
- محیط API: Local/QA و دیتابیس غیرProduction. هیچ کد Production در این بررسی تغییر نکرد.
- «پاس خودکار» فقط عبور تست‌های همان پروژه است. «پاس QA» یعنی درخواست واقعی به API محلی و بررسی پاسخ. «اثبات‌نشده» به معنی خرابی قطعی نیست.
- این گزارش نتیجهٔ اجرای تازه را از مدارک پیشین جدا می‌کند. آزمون‌های واقعی Provider و Stage عمومی در این نوبت اجرا نشده‌اند.

## نتیجهٔ اجرای تازه

| آزمون | نتیجه |
|---|---|
| رگرسیون بک‌اند | ۴۷ پروژه پاس؛ ۵ پروژه شکست از ۵۲ پروژه. جمعاً ۸ تست شکست‌خورده در پنج پروژه؛ تعداد کل تست‌های پاس‌شده در اسکریپت ثبت نشده است. |
| تست‌های فرانت‌اند | ۳۸۹ پاس، صفر شکست، ۲ Skip از ۳۹۱ |
| پنل ادمین Playwright | ۵۶ پاس از ۵۶؛ این تست‌ها عمدتاً از Fixture/Mock استفاده می‌کنند. |
| TypeScript، ESLint، Prettier | هر سه پاس |
| Health محلی | HTTP 200 |
| کنترل Role/Scope | ۸ بررسی پاس |
| Security Gate | ۶ پاس، صفر شکست |
| Capability API | Catalog، Pricing، Engagement و MarketingIntel با توکن ادمین پاس |

## وضعیت قابلیت‌ها

| ماژول | قابلیت‌های دارای مدرک | مانع یا مورد اثبات‌نشده | وضعیت |
|---|---|---|---|
| Identity | ورود کاربران QA؛ کنترل نقش Customer/Visitor/Driver/Admin و سطح دسترسی API پاس | یک تست Unit نقش شکست: `Create_fails_when_application_is_not_defined`. OTP واقعی، Refresh/Logout و Device در این نوبت E2E نشد | 🔴 رگرسیون ناقص |
| Customers | ۱۱۹ تست خودکار پاس؛ اتصال User/Customer/Store/Branch با توکن Customer در QA پاس؛ مسیرهای اختصاصی Customer دیگر عمدتاً ۴۰۳/۴۰۴ | یک Contract به‌دلیل نبود `SortOrder` شکست دارد. چهار مسیر `by-ids`، `search` و Categoryهای Customer/Store دیگر با توکن Customer عادی دادهٔ خارج از Scope برمی‌گردانند. گزارش تازه: `customers-current-20261114.md` | 🔴 خطای Contract و جداسازی داده |
| Catalog | هر ۱۰۰ تست خودکار پاس؛ Detail/Search/Barcode/Lookup با Context، Import معتبر/نامعتبر، Export، رد محصول غیرفعال و افزودن محصول فعال به Cart از API پاس. سبد موجود → Checkout → Order در UI واقعی پاس و Order به `Approved` رسید | مسیر Home/Product → Add to Cart در UI شکست دارد: Category و Vendors با 403، Availability با 200 ولی موجودی صفر کاذب. شرح در `customer-ui-checkout-20261111.md` | 🟢 API مستقیم؛ 🔴 شروع خرید از UI مشتری |
| Pricing | ۵۵ تست خودکار پاس؛ Audit قیمت و مالیات ۷٪ در QA اجرا شد؛ Cart، Preview، Order، Invoice و Payment داخلی همگی مبلغ ۱٬۲۱۵٬۰۰۰ ریال داشتند | Product detail مبلغ ۱٬۲۱۴٬۹۹۹٫۹۸ نشان داد: اختلاف گردکردن ۰٫۰۲ ریال با Resolve/Checkout. Payment Gateway واقعی اجرا نشد. شرح در `pricing-current-20261111.md` | 🟡؛ محاسبهٔ سفارش پاس، نمایش قیمت و Gateway ناقص |
| Engagement | چهار پروژهٔ تست پاس؛ Capability API پاس | Quota هم‌زمان، انقضا و Discount تا Invoice و Notification در QA این نوبت اجرا نشد | 🟡 |
| MarketingIntel | چهار پروژهٔ تست پاس؛ Dashboard با توکن ادمین پاس | اجرای واقعی Segment/Journey/Trigger/Scoring تا Delivery در این نوبت اجرا نشد | 🟡 |
| Assistant/AI | چهار پروژهٔ تست خودکار پاس | Mobile E2E در جست‌وجو شکست: ابزار Product فراخوانی نشد. کیفیت Dataset و Provider واقعی در این نوبت سبز نشد | 🔴 مسیر کسب‌وکار |
| SalesAi | چهار پروژهٔ تست خودکار پاس | Apply/Offer تا Cart/Order، قیمت Offer، انقضا و Quota در QA این نوبت اجرا نشد؛ Offer معتبر برای Gate فراهم نبود | 🟡 |
| Ordering/Cart | ۳۶۱ تست خودکار پاس؛ با Fixture تازه Add → Preview → Checkout → Order در QA پاس و Order به `Approved` رسید؛ تکرار Checkout همان Order ID را برگرداند | ۶ تست خودکار شکست دارند: چهار اختلاف نوع خطای InventoryForbidden و دو اختلاف OutOfStock/InsufficientStock. HTTP 409 قدیمی با Fixture تازه تکرار نشد؛ Race هم‌زمان اثبات نشده. گزارش تازه: `ordering-current-20261114.md` | 🟡 مسیر پایه؛ 🔴 رگرسیون خودکار |
| Inventory | چهار پروژهٔ تست خودکار پاس | Race واقعی دو رزرو، آزادسازی، Audit و Saga Recovery در این نوبت اثبات نشد؛ Fixture قبلی Order Item از پیش رزرو شده بود | 🟡 |
| Finance | چهار پروژهٔ تست خودکار پاس؛ دسترسی Admin به Finance و رد Customer پاس | Payment/Callback واقعی Sandbox، Refund و Reconciliation این نوبت اجرا نشد؛ اطلاعات درگاه موجود نیست | 🟡 |
| Notification | چهار پروژهٔ تست خودکار پاس | اجرای Smoke با توکن Customer برابر 403 بود و آزمون تحویل Provider محسوب نمی‌شود. SMS/Push/Email واقعی و Callback بدون محیط آزمایشی سرویس‌ها اثبات نشده‌اند | ⚪ اثبات‌نشده در Provider |
| FieldSales | چهار پروژهٔ تست خودکار پاس؛ مدرک قبلی Visit و Sync در QA موجود؛ Role/Scope این نوبت پاس | UI سفارش آنلاین Visitor در مدرک قبلی `storeId` را در درخواست Cart ارسال نمی‌کند؛ همهٔ حالت‌های خطای Offline و Credit E2E نشده‌اند | 🟡 |
| Driver/Delivery | دسترسی Driver به Route در Gate نقش‌ها پاس؛ مدرک قبلی تحویل یک Stop همراه Proof محلی موجود | Return بعد از تحویل به‌خاطر Order با وضعیت Approved رد شد؛ تحویل ناقص، اصلاح Stock و Sync واقعی این نوبت اجرا نشد | 🟡/🔴 مسیر Return |
| DataImport | ساختار ماژول در سورس وجود دارد | پروژهٔ تست و Gate مستقل برای آن در مجموعهٔ ۵۲ پروژه وجود ندارد؛ Import/Export مدیریتی Catalog جایگزین آزمون DataImport نیست | ⚪ اثبات‌نشده |
| زیرساخت | Health HTTP 200؛ دسترسی نقش‌ها و Security Gate پاس | قطع و بازیابی RabbitMQ، Outbox/DLQ، Load و استقرار مرحله‌ای در این نوبت اجرا نشد. Backup/Restore/Rollback بنا به درخواست قبلی کاربر از دامنه خارج است | 🟡 |
| Frontend/Admin | ۳۸۹ تست مستقیم، ۵۶ Playwright، TypeScript، ESLint و Prettier پاس | Playwright با Mock/Fixture است؛ اتصال واقعی همهٔ صفحات به API و مسیر کامل Customer/Visitor/Driver در این نوبت اثبات نشد | 🟢 تست محلی؛ 🟡 یکپارچگی واقعی |

## هشت شکست مشخص بک‌اند

1. Customers Contract: `CategoryAdministrationPreservesIdentityAndOrderingFields`؛ انتظار `SortOrder`، اما پاسخ Category فقط `Id/Name/Slug/IsActive/Color` دارد.
2. Identity Unit: `Create_fails_when_application_is_not_defined`؛ انتظار شکست ساخت Role بدون Application برآورده نشد.
3. Ordering Contract: `Stock_and_permission_failures_are_not_internal_server_errors`؛ انتظار HTTP 403، نتیجهٔ 400.
4. Ordering Integration: `Forbidden_inventory_is_403_not_500`؛ انتظار `Forbidden`، نتیجهٔ `Problem`.
5. Ordering Unit: دو تست نبود Stock انتظار `Carts.InsufficientStock` داشتند، نتیجهٔ `Carts.OutOfStock` بود؛ دو تست Forbidden انتظار `Forbidden` داشتند، نتیجهٔ `Problem` بود.

## تفسیر و اقدام بعدی

- شکست‌های قرارداد و Unit بالا نیازمند تعیین قرارداد مورد انتظار و سپس اصلاح تست یا کد مرتبط هستند؛ صرفاً از روی تفاوت انتظار/نتیجه نمی‌توان با قطعیت گفت کدام طرف غلط است.
- HTTP 409 در `add-products` پس از وجود قلم در Cart مشاهده شد. این شکست QA را باید با Cart تازه و بررسی RowVersion/Concurrency بازتولید کرد؛ در این نوبت علت ریشه‌ای قطعی تعیین نشد.
- برای اعلام آمادگی استقرار همهٔ قابلیت‌ها، Gateهای واقعی Assistant، Offer، Quota، Race، Payment/Notification Provider، Driver Return، DataImport و مسیرهای UI متصل به API باید جداگانه پاس شوند.

## مدارک اجرا

- `readiness-20261111162636.json` و `.md`: وضعیت ۵۲ پروژهٔ بک‌اند.
- اجرای مستقیم پنج پروژهٔ شکست‌خورده پس از پایان رگرسیون، همان ۸ شکست را تکرار کرد.
- خروجی‌های این نوبت: `pnpm test`، `pnpm test:e2e:admin --reporter=line`، `pnpm typecheck`، `pnpm lint`، `pnpm format` و Gateهای Health/Role/Security/Capability.

</div>
