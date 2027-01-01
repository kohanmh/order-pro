# تست‌های رگرسیون تخفیف حجمی و حذف QuantityUnit

## بازتولید و رفع خطای Dapper

فایل: `OrderPro.Service/src/Modules/Engagement/tests/OrderPro.Modules.Engagement.IntegrationTests/VolumeQuantityUnitDropSqlTests.cs`

- بارگذاری Amazing و SchemeLoader برای طرح حجمی با سه پله `Unit`/`Carton`/`Amount` و پاداش درصد، مبلغ ثابت و جایزه، بدون ستون سرآیند
- ارتقا از شمای قبلی با `QuantityUnit = ''`، سپس حذف ستون و خواندن موفق هر سه پله
- طرح نامعتبر کنار گذاشته می‌شود و طرح معتبر باقی می‌ماند؛ هم در SchemeLoader و هم در Amazing loader

اجرا روی SQL Server آزمایشی مستقل: ۲۸ تست یکپارچه Engagement موفق، بدون Skip.

## تست‌های موجود مرتبط

- `IndependentVolumeTierSqlTests`
- `CartonTierLoadingSqlTests`
- `DiscountCandidateParitySqlTests`
- `GetAdminDiscountQueryHandlerSqlTests`
- تست‌های واحد موتور، پله مستقل، کارتن و وضعیت موبایل
- تست پیشنهاد سبد Ordering، از جمله جایزه و موجودی

## Frontend

- `Frontend/tests/engagement-discount-form-validation.test.mjs`: ثبت طرح حجمی بدون `quantityUnit` سرآیند
- `Frontend/tests/engagement-discount-pack-roundtrip.test.mjs`: بدنه بسته‌شده نباید `quantityUnit` داشته باشد

`pnpm test`: ۸۴۰ تست، ۸۳۷ موفق، ۳ ردشده قبلی، ۰ ناموفق.

## دستیار

`Discount_suggestions_keep_tier_basis_reward_and_target` حفظ `calculationBasis`، `rewardKind`، `tierId` و `targetQuantity` را در خلاصه ابزار بررسی می‌کند.

## موارد تأییدنشده در این اجرا

- مرورگر Admin و Customer به‌صورت دستی اجرا نشد
- تطبیق سرتاسری Stage برای checkout و reorder اجرا نشد
- تست مرورگر Playwright اجرا نشد
