<div dir="rtl">

# گزارش بررسی Frontend و Admin

تاریخ اجرا: ۱۴۰۴/۰۸/۱۹ — ۲۰۲۶-۱۱-۱۰ ۱۰:۴۹

## محدوده و نسخه

- Frontend: `D:\Projects\fullorderpro\Frontend`
- Backend مرجع Permissionها: `D:\Projects\fullorderpro\OrderPro`
- محیط: Local QA/Development؛ هیچ درخواست یا تغییری روی Production انجام نشد.
- تست‌ها روی سورس فعلی workspace اجرا شدند.

## خلاصه نتیجه

| دروازه | نتیجه |
|---|---:|
| تست‌های مستقیم Frontend (`tests/*.test.mjs`) | ۳۸۷ تست: ۳۸۲ Pass، ۳ Fail، ۲ Skip |
| TypeScript (`tsc -b`) | Pass |
| ESLint با `--max-warnings=0` | Fail؛ یک Warning در تست موجود |
| Prettier baseline | Fail؛ ۱۷۹۶ فایل با baseline فعلی هم‌راستا نیستند |
| Playwright Admin E2E | ۵۶ تست: ۱۹ Pass، ۳۷ Fail |
| وضعیت کلی Frontend/Admin | `NOT READY` |

## تست‌های مستقیم Frontend

سه شکست قطعی در تست‌های ساختاری/قراردادی:

| تست | نتیجه | علت مشاهده‌شده |
|---|---|---|
| `frontend permission catalog matches every backend Permissions.cs name` | Fail | کاتالوگ Frontend همهٔ Permissionهای Backend را ندارد. موارد غایب: `customer-app:access`، `customer-assistant:write`، `customer-carts:write`، `customer-catalog:read`، `customer-checkout:write`، `customer-consents:write`، `customer-devices:write`، `customer-finance:read`، `customer-finance:write`، `customer-methods:read`، `customer-orders:read`، `customer-pricing:read`، `customer-profile:read`، `customer-promotions:read`، `customer-push:write`، `customer-wishlist:write`، `driver-routes` و `visitor-app:access`. |
| `admin shell uses document scroll; forms are not nested overflow panes` | Fail | `apps/admin-web/src/layouts/app-layout.tsx` هنوز از `h-dvh overflow-hidden` استفاده می‌کند، درحالی‌که تست `min-h-dvh` و نبودن `overflow-hidden` در Shell را الزام می‌کند. |
| `home vendors honor the store activation flag` | Fail | `apps/customer/src/features/home/pages/home/sections/vendors-section.tsx` برای Vendor غیرفعال `disabled={inactive}` ندارد؛ فقط opacity و رنگ تغییر کرده و `onPress` همچنان قابل اجراست. |

### دروازه‌های موفق مستقیم

- API Client، Error Mapping و Resilience: Pass.
- Auth Refresh و Logout: Pass.
- Cart و Offline Sync پایه: Pass.
- تست‌های معماری، قرارداد و فرم‌های مستقل موجود: Pass در مجموعهٔ اجراشده.

## Playwright Admin E2E

اجرای `playwright.admin.config.mjs` با ۵۶ سناریو انجام شد:

- ۱۹ سناریو Pass.
- ۳۷ سناریو Fail.
- ۰ سناریوی سبز قابل اعلام برای کل E2E نیست.

### گروه‌های شکست

| گروه | تعداد | نمونهٔ خطا |
|---|---:|---|
| Admin operations | ۱۴ | فیلدهای فرم/دیالوگ پیدا نشدند، دکمهٔ «ذخیره امن» در زمان مورد انتظار حاضر نشد، و چند عملیات ۳۰ ثانیه Timeout شدند. |
| Admin pages و Accessibility/Responsive | ۶ | صفحه‌های Customers، Finance و FieldSales آمادهٔ مورد انتظار نشدند؛ تست viewport و نام قابل‌دسترسی کنترل‌ها شکست خورد؛ deep-link بدون نقش نیز به وضعیت مورد انتظار نرسید. |
| Customer Admin | ۸ | Region آماده نشد، دادهٔ Customer/نتیجهٔ جست‌وجو حاضر نبود، Retry و idempotent submit قابل اثبات نبود و تست‌های عرض ۳۹۰/۶۰۰/۱۲۸۰/۱۴۴۰ شکست خوردند. |
| Product List P0 | ۸ | دادهٔ Fixture مانند `محصول 1` در لیست ظاهر نشد یا کنترل‌های Permission/CRUD در زمان تست قابل مشاهده نبودند. |
| Route Error Boundary | ۱ | پیام خطای مورد انتظار در مسیر شبیه‌سازی‌شده نمایش داده نشد. |

فایل‌های screenshot، trace و `error-context.md` برای هر شکست در `D:\Projects\fullorderpro\Frontend\test-results\admin` تولید شدند.

### تفسیر E2E

این ۳۷ شکست را نباید یک‌جا به‌عنوان ۳۷ باگ Production اعلام کرد. بخشی از آن‌ها به آماده‌نبودن Fixture/API/Permission در اجرای E2E مربوط است؛ بااین‌حال تا زمانی که همان سناریوها با دادهٔ QA پایدار و پاسخ API قابل ثبت دوباره پاس نشوند، وضعیت آن‌ها `Fail` باقی می‌ماند و سبز اعلام نمی‌شوند.

## کیفیت ابزار و Baseline

### TypeScript

`tsc -b` با کد خروجی صفر تمام شد.

### ESLint

با `--max-warnings=0` شکست خورد:

```text
tests/frontend-security-surface.test.mjs:3:37
'statSync' is defined but never used (no-unused-vars)
```

این Warning در فایل تست است، اما چون حد مجاز Warning صفر است، دروازهٔ lint را قرمز می‌کند.

### Prettier

`prettier --check .` با baseline فعلی شکست خورد و ۱۷۹۶ فایل را ناسازگار گزارش کرد. این نتیجه بیشتر نشان‌دهندهٔ نبودن baseline قابل‌اعتماد/هم‌راستا است و نباید بدون تعیین دامنهٔ فرمت‌گذاری به‌صورت اصلاح کورکورانه روی کل مخزن اجرا شود.

## تغییرات انجام‌شده

- در این بررسی هیچ فایل Production در Backend یا Frontend ویرایش نشد.
- فقط تست‌ها و ابزارهای موجود اجرا شدند و خروجی Playwright در `test-results` ایجاد شد.
- وضعیت تغییرات قبلی workspace حفظ شد و reset/checkout انجام نشد.

## اقدامات لازم برای سبزشدن

1. قرارداد Permission را یک‌منبع کنید: یا کاتالوگ Frontend باید ۱۸ Permission غایب را پوشش دهد، یا تست باید صریحاً فقط Permissionهای Admin UI را مقایسه کند؛ تصمیم باید با قرارداد Backend هماهنگ باشد.
2. برای `VendorsSection` کنترل Vendor غیرفعال را واقعاً disabled کنید و کلیک آن را مسدود کنید.
3. اختلاف Layout را تعیین تکلیف کنید: Shell باید طبق قرارداد تست از document scroll استفاده کند؛ سپس تست viewport و table regions را دوباره اجرا کنید.
4. Fixture پایدار Admin E2E بسازید: User/Role/Permission، Customer، Product و پاسخ‌های API باید قبل از هر تست seed یا mock شوند.
5. E2Eهای Customers، Product List و Admin Operations را پس از تثبیت Fixture به‌صورت مستقل دوباره اجرا کنید؛ هر Timeout باید با trace و پاسخ API طبقه‌بندی شود.
6. Warning فایل `frontend-security-surface.test.mjs` را برطرف کنید تا ESLint سبز شود.
7. برای Prettier ابتدا baseline و دامنهٔ فایل‌های مشمول را مشخص کنید؛ تا آن زمان این دروازه `BLOCKED/BASELINE` است، نه اصلاح دسته‌جمعی همهٔ ۱۷۹۶ فایل.

## نتیجه نهایی

```yaml
FrontendUnitAndContract: FAIL
FrontendTypecheck: PASS
FrontendLint: FAIL
FrontendFormat: FAIL_BASELINE
AdminE2E: FAIL
Overall: NOT_READY
ProductionCodeChanged: false
```

</div>
