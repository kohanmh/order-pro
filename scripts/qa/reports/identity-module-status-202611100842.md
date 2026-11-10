# گزارش وضعیت ماژول Identity و احراز هویت

## محیط و نسخه

- محیط اجرا: QA/Development محلی (`http://localhost:5000`)
- پایگاه‌داده: `OrderProDb` غیرProduction
- Keycloak: Realm `orderpro`
- هدف: بررسی Login، Refresh، Logout، OTP، Device، Keycloak و Role/Scope

## نتیجهٔ تست‌ها

| بخش | نتیجه |
|---|---:|
| Unit | 29 Pass / 0 Fail |
| Contract | 2 Pass / 0 Fail |
| Integration | 2 Pass / 0 Fail |
| Architecture | 27 Pass / 0 Fail |
| مجموع تست‌های خودکار Identity | **60 Pass / 0 Fail** |
| Identity smoke روی API | **7 Pass / 2 Blocked** |
| Security Stage Gate | **6 Pass / 0 Fail** |
| Role/Scope Stage | **8 Pass / 0 Fail** |
| Health | **HTTP 200؛ همهٔ مؤلفه‌ها Healthy** |
| Keycloak discovery | **localhost و آدرس سرور هر دو HTTP 200** |

## سناریوهای سبز

- Login موفق و صدور Access/Refresh Token
- Login ناموفق و رد شدن با HTTP 400
- Refresh Token و چرخش Tokenها
- ثبت دستگاه
- دریافت Scope مشتری خود
- جلوگیری از دسترسی مشتری به مشتری دیگر (HTTP 403)
- Logout و ابطال Refresh Token (HTTP 401 پس از Logout)
- ناشناس و Bearer خراب برای مسیرهای محافظت‌شده (HTTP 401)
- Customer به Driver Routes (HTTP 403)
- Customer به Finance Admin (HTTP 403)
- Driver به Driver Routes (HTTP 200)
- Admin به Finance Admin و مدیریت Visit (HTTP 200)

## تنها مانع باقی‌مانده

OTP واقعی هنوز سبز نیست. Endpoint ارسال OTP ابتدا HTTP 200 برگرداند، اما رکورد تحویل SMS در QA با وضعیت `Failed` ثبت شد و خطای Provider این بود:

`http-401: ApiKey معتبر نمی باشد`

در اجرای بعدی به‌علت Rate Limit، پاسخ HTTP 429 دریافت شد. بنابراین مشکل فعلی Credential/تنظیمات Provider پیامک است؛ منطق Identity و کنترل دسترسی در این بررسی Fail نشده است.

برای سبزشدن کامل OTP:

1. API Key معتبر Provider در تنظیمات QA/Notification قرار گیرد.
2. یک شمارهٔ QA دریافت‌کننده معرفی شود.
3. کد واقعی SMS در `ORDERPRO_E2E_IDENTITY_OTP_CODE` قرار گیرد.
4. اسکریپت `scripts/qa/identity-auth-smoke.ps1` دوباره اجرا شود.

تا پیش از این کار، وضعیت رسمی Identity باید `NOT READY (OTP BLOCKED)` باقی بماند؛ اعلام سبز کامل بدون تأیید SMS واقعی مجاز نیست.

## فایل‌های اجرا و تغییرات QA

- `scripts/qa/identity-auth-smoke.ps1`
- `scripts/qa/security-stage-gate.ps1`
- `scripts/qa/seed-qa-fixtures.ps1`
- `scripts/qa/reports/identity-readiness-20261110081500.md`
- `scripts/qa/reports/qa-fixtures-20261110043426.json`

تغییرات انجام‌شده محدود به Fixture و اسکریپت‌های QA است: کاربر Customer بدون نقش Admin ساخته می‌شود و کاربر Admin آزمایشی از نقش Super User استفاده می‌کند تا تست Role/Scope معتبر باشد. در Production کدی تغییر داده نشده است.
