<div dir="rtl" lang="fa">

# گزارش وضعیت اولیه و تحلیل اثر یکپارچه‌سازی تخفیف پلکانی

تاریخ بررسی: ۳۰ دسامبر ۲۰۲۶

این گزارش فاز صفر مأموریت یکپارچه‌سازی تخفیف حجمی و تخفیف ترکیبی در مدل واحد «تخفیف پلکانی» است. هیچ تغییری روی دیتابیس واقعی، Stage یا Production اعمال نشده است.

## ۱. کنترل وضعیت پروژه

### ۱.۱ Backend — OrderPro.Service

| مورد | مقدار ثبت‌شده |
| --- | --- |
| مسیر | `OrderPro.Service` داخل Workspace |
| برنچ | `develop` |
| HEAD | `fd8cf659fb259c75655234b315b382a1df4901e3` |
| وضعیت Git | تمیز؛ هم‌تراز با `origin/develop` |
| تغییرات ثبت‌نشده | ندارد |
| Target Framework | `net10.0` |
| EF Core | `Microsoft.EntityFrameworkCore.SqlServer` نسخه `10.0.11` |
| SDK نصب‌شده در محیط | `10.0.404` |
| Solution | `OrderPro.slnx` |
| دستور رسمی Restore | `dotnet restore OrderPro.slnx` |
| دستور رسمی Build | `dotnet build OrderPro.slnx --no-restore` |
| دستور رسمی Test | `dotnet test --solution OrderPro.slnx --no-restore --max-parallel-test-modules 3` |

پروژه‌های تست FieldSales در Solution با `Build Solution="Debug|*` Project="false"` علامت خورده‌اند و باید جداگانه اجرا شوند.

### ۱.۲ Frontend

| مورد | مقدار ثبت‌شده |
| --- | --- |
| مسیر | `Frontend` داخل Workspace |
| برنچ | `develop` |
| HEAD | `b4d7232566b9ac679a727d50a78a9587853854ff` |
| وضعیت Git | تمیز؛ هم‌تراز با `origin/develop` |
| تغییرات ثبت‌نشده | ندارد |
| ساختار | pnpm workspaces + Turborepo؛ اپ‌ها: `admin-web`، `customer`، `sales`، `driver` |
| Node | `v26.15.0` |
| pnpm نصب‌شده در محیط | `12.29.0` |
| `packageManager` اعلام‌شده در ریشه | `pnpm@10.15.0` |
| دستور رسمی نصب | `corepack pnpm install --frozen-lockfile` |
| دستور رسمی Test | `corepack pnpm test` |
| دستور رسمی Typecheck | `corepack pnpm typecheck` |
| دستور رسمی Lint | `corepack pnpm lint` |

`corepack` در PATH این محیط پیدا نشد. `pnpm` از مسیر npm در دسترس است.

### ۱.۳ دستورالعمل‌های عامل

- Backend: `OrderPro.Service/AGENTS.md` و قوانین `.cursor/rules/00-core.mdc` تا `11-application-slice-files.mdc`
- Frontend: `Frontend/AGENTS.md` و `Frontend/agent-rules/`
- فایل `Frontend/agent-handoff.md` مربوط به کار قبلی «حدود تعداد کالای متمایز روی پله حجمی» است و کار این مأموریت را مسدود نمی‌کند.

### ۱.۴ محیط آزمون SQL

سرویس ویندوزی SQL Server و LocalDB در این محیط پیدا نشد. کانتینر Docker با نام `OrderPro.EngagementSqlTest` و تصویر `mcr.microsoft.com/mssql/server:2022-latest` روی پورت میزبان `14333` در حال اجرا است. این نمونه فقط برای دیتابیس تست ایزوله استفاده می‌شود. هیچ اتصال Stage یا Production در این مأموریت استفاده نمی‌شود.

منبع NuGet داخلی `https://nexus.pakhshmart.com/repository/nuget-group/index.json` در زمان بررسی اولیه خطای SSL داد. Restore رسمی بدون دسترسی به آن منبع کامل نمی‌شود.

## ۲. تفکیک انواع تخفیف

| نوع | شناسه فنی | منبع تعریف کالا و شرط | مسیر محاسبه فعلی | داخل دامنه این مأموریت |
| --- | --- | --- | --- | --- |
| محصول | `DiscountCategory.Product` | `DiscountProducts` و دسته‌بندی | مبلغ اسمی روی خطوط مشمول | خیر |
| سبد | `DiscountCategory.Cart` | حداقل مبلغ سبد و هدف‌گیری اختیاری | مبلغ اسمی روی سبد | خیر |
| پرداخت | `DiscountCategory.Payment` | `PaymentMethodId` | شرط روش پرداخت | خیر |
| ترکیبی | `DiscountCategory.Combo` | `ComboRulesJson` یا `DiscountProducts.Quantity` | `ComboDiscountRules.Evaluate` | بله؛ باید به مدل پلکانی منتقل شود |
| حجمی | `DiscountCategory.Volume` | `DiscountTiers` + `DiscountTierProducts` | مبنای واحد `CalculationBasis` | بله؛ مدل واحد نهایی |

کوپن یک `DiscountCategory` جدا نیست و روی طرح‌های دارای کد اعمال می‌شود. رفتار کوپن، روش پرداخت، رزرو و مالیات خارج از بازنویسی این مأموریت است و باید حفظ شود.

`DiscountQuantityUnit` پس از Migration `20261229120000_DropDiscountQuantityUnit` از هدر طرح حذف شده است. نام آن فقط به‌عنوان alias قدیمی `Piece`/`Rial` در `VolumeCalculationBases` باقی مانده است. قابلیت‌های نامرتبطی که هنوز از واحد تعداد کالا استفاده می‌کنند حذف نمی‌شوند.

## ۳. فایل‌های مبنای Backend

`DiscountPolicies.cs` در سورس وجود ندارد. سیاست‌ها در پوشه‌های `Eligibility` و `Presentation` پخش شده‌اند.

| فایل | کلاس | مسئولیت فعلی | تغییر موردنیاز |
| --- | --- | --- | --- |
| `Domain/Discounts/Discount.cs` | `Discount` | ریشه طرح؛ `ComboRules`؛ جایگزینی پله‌ها | حذف وابستگی اجرایی Combo؛ آمادگی طرح پلکانی با مدل جدید |
| `Domain/Discounts/DiscountEnums.cs` | `DiscountCategory` و enumهای حجم | `Combo` و `Volume` جدا؛ `VolumeCalculationBasis` | حفظ مقدار `Volume`؛ حذف مصرف اجرایی `Combo` پس از انتقال؛ حذف انتخاب مبنای واحد |
| `Domain/Discounts/DiscountEngine.cs` | `DiscountEngine` | مسیر جدا برای Combo و Volume؛ Volume از `MinimumCartAmount` مستثنا است | موتور واحد پلکانی؛ اعمال `MinimumCartAmount` روی طرح پلکانی |
| `Domain/Discounts/DiscountTiers/DiscountTier.cs` | `DiscountTier` | `CalculationBasis`، `ThresholdFrom`/`To`؛ `MinQuantity`/`MaxQuantity` مشتق | هشت حد مستقل + `RewardScope` |
| `Domain/Discounts/DiscountTiers/DiscountTierProduct.cs` | `DiscountTierProduct` | فقط `ProductId` | `MinQuantity`، `MaxQuantity`، `IsRequired` |
| `Domain/Discounts/DiscountTiers/DiscountTierGiftOption.cs` | `DiscountTierGiftOption` | گزینه جایزه پله | حفظ؛ استفاده مشترک پس از انتقال Combo |
| `Domain/Discounts/DiscountTiers/DiscountTierGiftOptionItem.cs` | `DiscountTierGiftOptionItem` | قلم جایزه | حفظ |
| `Domain/Discounts/ComboDiscountRules.cs` | `ComboDiscountRules` و enumهای وابسته | ارزیابی JSON ترکیبی | پوشش رفتار در موتور جدید؛ حذف پس از تست برابری |
| `Domain/Discounts/Calculations/VolumeTierMetricCalculator.cs` | `VolumeTierMetricCalculator` | یک معیار بر اساس مبنا | محاسبه چهار معیار مستقل روی کالاهای Qualified |
| `Domain/Discounts/Calculations/VolumeTierEligibilityEvaluator.cs` | `VolumeTierEligibilityEvaluator` | احراز یک پله با یک مبنا | ارزیابی شرایط کالا + چهار محدوده AND |
| `Domain/Discounts/Calculations/VolumeTierSelector.cs` | `VolumeTierSelector` | بالاترین `TierOrder` واجد شرایط | حفظ قاعده انتخاب؛ تطبیق با نتیجه جدید |
| `Domain/Discounts/Calculations/DistinctProductConditionPolicy.cs` | `DistinctProductConditionPolicy` | شمارش ProductId متمایز | شمارش فقط کالاهای Qualified |
| `BuildingBlocks.Domain/PositiveFractionMath.cs` | `PositiveFractionMath` | جمع و مقایسه دقیق کسر کارتن | حفظ و استفاده برای شرط کارتن |
| `Domain/Discounts/Eligibility/DiscountAudiencePolicy.cs` | `DiscountAudiencePolicy` | مخاطب طرح | بدون تغییر معنای کسب‌وکار |
| `Domain/Discounts/Eligibility/DiscountBranchScopePolicy.cs` | `DiscountBranchScopePolicy` | محدوده شعبه | حفظ؛ محاسبه فقط در شرکت پخش و شعبه طرح |
| `Application/Abstractions/Discounts/DiscountSchemeLoader.cs` | `DiscountSchemeLoader` | بارگذاری طرح، پله، کالا، جایزه، `ComboRulesJson` | خواندن ستون‌های جدید؛ حذف وابستگی اجرایی Combo پس از انتقال |
| `Infrastructure/Discounts/DiscountRepository.cs` | `DiscountRepository` | همگام‌سازی پله و کالا | ذخیره شرایط کالا و حدود جدید |
| `Infrastructure/Discounts/Configurations/DiscountConfiguration.cs` | `DiscountConfiguration` | نگاشت `ComboRulesJson` | حذف نگاشت پس از Contract |
| `Infrastructure/Discounts/Configurations/DiscountTierConfiguration.cs` | `DiscountTierConfiguration` | ستون‌های فعلی پله | نگاشت ستون‌های جدید و قیود |
| `Application/Abstractions/Discounts/DiscountDataRow.cs` | `DiscountDataRow` | ردیف Dapper طرح | حذف `ComboRulesJson` پس از Contract |
| `Application/Abstractions/Discounts/DiscountTierDataRow.cs` | `DiscountTierDataRow` | ردیف Dapper پله | ستون‌های جدید با نوع دقیق |
| `Application/Discounts/Shared/DiscountAdminModels.cs` | `DiscountTierInput` | قرارداد ثبت پله با مبنا | قرارداد هشت حد + `products[]` |
| `Application/Discounts/Commands/CreateDiscount/CreateDiscountCommandHandler.cs` | `CreateDiscountCommandHandler` | ثبت Volume یا Combo | ثبت مدل واحد پلکانی |
| `Application/Discounts/Queries/GetAdminDiscount/GetAdminDiscountQueryHandler.cs` | `GetAdminDiscountQueryHandler` | جزئیات ادمین | بازگرداندن شرایط پله و کالا |
| `Domain/Discounts/DiscountDiscovery.cs` | `DiscountDiscoveryPolicy` | راهنمای پیشرفت | پیشرفت چندشرطی |
| `Application/Promotions/Queries/GetAmazingProductCandidates/AmazingProductCandidateLoader.cs` | `AmazingProductCandidateLoader` | کاندیدای شگفت‌انگیز Volume/Combo | مدل واحد و فیلتر `DiscountTierProducts` |
| `Application/Promotions/Queries/GetAmazingProductCandidates/GetAmazingProductCandidatesQueryHandler.cs` | Handler | فیلتر کاندیدا | حذف شاخه Combo مستقل |
| `Application/Promotions/Queries/GetDiscountHints/GetDiscountHintsQueryHandler.cs` | Handler | راهنمای تخفیف | مدل واحد |
| `Application/Promotions/Queries/GetUpsellPitches/GetUpsellPitchesQueryHandler.cs` | Handler | پیشنهاد ارتقا | مدل واحد |
| `Application/Promotions/Queries/GetMobilePromotionStatus/PromotionStatusEvaluator.cs` | `PromotionStatusEvaluator` | وضعیت Volume و Combo | قرارداد چندبعدی جدید |
| `Application/Promotions/Queries/GetMobilePromotionStatus/MobilePromotionStatusPolicy.cs` | `MobilePromotionStatusPolicy` | کد وضعیت موبایل | کدهای وضعیت جدید |
| `Domain/Discounts/Presentation/VolumeIndependentProgressPolicy.cs` | `VolumeIndependentProgressPolicy` | پیشرفت یک مبنا | چهار نوار پیشرفت مستقل |
| `Domain/Discounts/Presentation/ProductPricePreviewPolicy.cs` | `ProductPricePreviewPolicy` | پیش‌نمایش قیمت | عدم نمایش پاداش اعمال‌نشده به‌عنوان قطعی |
| `Application/Promotions/Queries/GetPromotions/DiscoveryText.cs` | `DiscoveryText` | متن کشف طرح | متن فارسی مدل پلکانی |
| `Application/Discounts/Shared/VolumeTierProducts.cs` | `VolumeTierProducts` | جمع‌آوری ProductId پله | جمع‌آوری از `products` با شرایط کالا |

## ۴. ساختار فعلی دیتابیس مرتبط

### ۴.۱ `engagement.DiscountTiers`

ستون‌های فعلی مؤثر:

- `Id`، `DiscountId`، `TierOrder`
- `CalculationBasis` از نوع `nvarchar(10)` با مقادیر رشته‌ای `Unit`، `Carton`، `Amount`، `None`
- `ThresholdFrom` و `ThresholdTo` از نوع `decimal(18,6)` و nullable
- `MinDistinctProducts`، `MaxDistinctProducts`
- `RewardKind`، `PercentValue`، `FixedAmount`

`MinQuantity` و `MaxQuantity` روی Entity فقط alias محاسباتی `ThresholdFrom`/`ThresholdTo` هستند و ستون واقعی نیستند.

`OutsourceID` روی جدول پله وجود ندارد. کلیدهای Outsource روی `engagement.Discounts` هستند و در این مأموریت حفظ می‌شوند.

ایندکس یکتای فعلی: `DiscountId + TierOrder`.

ایندکس `IX_DiscountTiers_DiscountId_ThresholdFrom` به ستون قدیمی وابسته است و در مرحله Contract همراه ستون حذف یا با ساختار جدید ناسازگار می‌شود. ایندکس نامرتبط جدید ساخته نمی‌شود.

### ۴.۲ `engagement.DiscountTierProducts`

ستون‌های فعلی: `Id`، `DiscountTierId`، `ProductId`.

قید یکتای فعلی: `DiscountTierId + ProductId`.

### ۴.۳ `engagement.Discounts`

- `Category` به‌صورت رشته ذخیره می‌شود (`Combo` / `Volume` / …). مقدار عددی Enum در دیتابیس استفاده نمی‌شود.
- `ComboRulesJson` مدل ترکیبی را نگه می‌دارد.
- `MinimumCartAmount` حداقل مبلغ عمومی سبد است و باید از `MinAmount` پله جدا بماند.

### ۴.۴ جداول جایزه

`DiscountTierGiftOptions` و `DiscountTierGiftOptionItems` حفظ می‌شوند. جوایز Combo باید به همین جداول منتقل شوند.

### ۴.۵ `DiscountCustomers`

ساختار و ایندکس‌های این جدول در این مأموریت تغییر نمی‌کند.

## ۵. رفتار فعلی که باید به مدل جدید نگاشت شود

### ۵.۱ تخفیف حجمی

هر پله یک مبنای واحد دارد. فقط همان معیار با `ThresholdFrom`/`ThresholdTo` مقایسه می‌شود. حدود تعداد کالای متمایز اختیاری است. انتخاب برنده بالاترین `TierOrder` واجد شرایط است. کالاهای پله شرط تعداد اختصاصی، اجباری بودن و سقف تعداد ندارند. `RewardScope` حجمی فعلی معادل اعمال پاداش روی خطوط مشمول همان پله است.

نگاشت داده معتبر قبلی:

| مبنای قدیمی | مقدار قدیمی | مقصد |
| --- | --- | --- |
| `Unit` | `ThresholdFrom` / `ThresholdTo` | `MinQuantity` / `MaxQuantity` |
| `Carton` | `ThresholdFrom` / `ThresholdTo` | `MinCartons` / `MaxCartons` |
| `Amount` | `ThresholdFrom` / `ThresholdTo` | `MinAmount` / `MaxAmount` |
| `None` | بدون حد خرید | همه حدود تجمیعی NULL؛ حدود سطر حفظ می‌شود |

شناسه مبنا در دیتابیس رشته است، نه عدد Enum. Migration باید از همین Mapping واقعی استفاده کند.

### ۵.۲ تخفیف ترکیبی

مدل JSON:

- `AnyPositive` → حضور مثبت کالا
- `Exact` → تعداد دقیق
- `AtLeast` → حداقل تعداد
- `IsRequired`
- `MinimumDistinctProducts` / `MaximumDistinctProducts`
- `QualifiedProducts` / `AllPresentProducts`
- پاداش درصدی، مبلغ ثابت یا انتخاب جایزه روی هدر طرح

مسیر قدیمی بدون `ComboRulesJson` از `ProductQuantities` استفاده می‌کند: همه کالاها اجباری‌اند؛ Quantity مثبت یعنی تعداد دقیق؛ Quantity صفر یا خالی یعنی حضور مثبت.

طرح ترکیبی فعلی می‌تواند کالاهای سبد را در محدوده صلاحیت گسترده‌تری نسبت به یک شعبه جمع کند. مدل جدید باید شرط را فقط در شرکت پخش و شعبه معتبر همان طرح بسنجد. این تفاوت رفتاری باید در تست برابری مستند شود.

طرح ترکیبی دارای هدف‌گیری دسته‌بندی که با فهرست صریح کالا قابل تبدیل دقیق نیست، خودکار به طرح عمومی تبدیل نمی‌شود.

## ۶. وابستگی‌های Frontend

### ۶.۱ Admin

| فایل | مسئولیت فعلی | تغییر موردنیاز |
| --- | --- | --- |
| `combo-rules.ts` | مدل قواعد ترکیبی | حذف پس از انتقال |
| `combo-rules-fields.tsx` | فرم ترکیبی | حذف پس از انتقال |
| `comboGiftDraft.ts` | پیش‌نویس جایزه ترکیبی | حذف پس از انتقال |
| `combo-discount-page.tsx` | صفحه مستقل ترکیبی | حذف منو؛ Redirect ویرایش به صفحه پلکانی |
| `volumeTierDraft.ts` | پیش‌نویس پله با `calculationBasis` | هشت حد + شرایط کالا + `rewardScope` |
| `volume-tier-editor.tsx` | ویرایشگر پله | حذف انتخاب مبنا؛ جدول کالا با حداقل/حداکثر/اجباری |
| `volume-tier-product-picker.tsx` | انتخاب کالای پله | حفظ شرایط کالا پس از جست‌وجو و صفحه‌بندی |
| `volume-discount-page.tsx` | صفحه حجمی | عنوان «تخفیف پلکانی» |
| `volume-model.ts` | فهرست و کپی طرح | حفظ شرایط جدید در Clone |
| `volume-list.tsx` | فهرست حجمی | عنوان و خلاصه فارسی پله |
| `volume-dialog.tsx` | جزئیات طرح | نمایش مدل جدید |
| `resolveVolumeSchemeVendor.ts` | یکتایی شرکت پخش | اعمال روی کالاهای پله مدل جدید |
| `volume-gift-product-field.tsx` | انتخاب کالای جایزه | حفظ |

منوهای فعلی: «تخفیف حجمی» و «تخفیف ترکیبی» با مجوز `discounts-read`. ثبت و ویرایش با `engagement-manage`. حذف ترکیبی در UI فعلی غیرفعال است. حذف منوی ترکیبی نباید سطح دسترسی نقش‌ها را افزایش دهد.

قرارداد نوشتن فعلی Admin در `pack-discount-write.mapper.ts` و `discount.schema.ts` است. مسیر فهرست جدا است: `engagement/admin/volume-discounts` و `engagement/admin/combo-discounts`.

### ۶.۲ Customer

مسیرهای وابسته: کارت محصول، صفحه محصول، فهرست طرح‌ها، جزئیات طرح، سبد، پیشنهاد تخفیف، Checkout، هدیه حجمی، وضعیت گروهی طرح.

خواننده‌های فعلی `promotionStatus.ts` و `productDiscountProgress.ts` هنوز `calculationBasis` و `comboQualification` را می‌خوانند.

### ۶.۳ Sales

اپ فروش UI مستقل تخفیف حجمی یا ترکیبی ندارد.

## ۷. Ordering، Catalog و دستیار

| محل | وابستگی | تغییر موردنیاز |
| --- | --- | --- |
| `Ordering/.../IndependentVolumeSuggestionPlanner.cs` | پیشنهاد بر اساس مبنای واحد پله | پیشنهاد چندشرطی با موتور مشترک |
| `Ordering/.../ComboCandidateTarget.cs` و `ComboTargetPlan.cs` | پیشنهاد ترکیبی مستقل | حذف پس از پوشش مدل جدید |
| مسیرهای هدیه سبد | انتخاب جایزه پله | حفظ کنترل موجودی، شعبه و جلوگیری از انتخاب پله دیگر |
| Catalog قیمت ویترین و طرح محصول | نمایش طرح و درصد | تفکیک تخفیف اعمال‌شده از امکان دریافت |
| Assistant tools | `get_cart_discount_hints` و `get_cart_discount_suggestions` | مصرف نتیجه موتور و Quote؛ بدون محاسبه مالی مستقل |

## ۸. Import، Export و Clone

- Handler اختصاصی Import یا Clone تخفیف در Engagement پیدا نشد.
- Export فعلی `ExportEngagementMasterData` فقط فیلدهای هدر طرح را CSV می‌کند و پله، کالا یا جایزه را ندارد.
- مجوز `engagement-import` در Identity seed شده است.
- Clone فعلی فقط در UI فهرست حجمی با `copyDraft` انجام می‌شود.

برای پذیرش فاز ۹ باید Import چندبرگی، Export کامل و Clone سمت سرور با همان اعتبارسنجی Domain اضافه شود.

## ۹. تست‌های فعلی مرتبط

Unit: `DiscountEngineTests`، `IndependentVolumeTierTests`، `VolumeTierDistinctProductTests`، `VolumeTierAcceptanceTests`، `CartonVolumeDiscountTests`، تست‌های وضعیت موبایل و قیمت.

Integration SQL: `IndependentVolumeTierSqlTests`، `ComboRulesMigrationTests`، `GetAdminDiscountQueryHandlerSqlTests`، `CartonTierLoadingSqlTests`، `DiscountCandidateParitySqlTests`. این تست‌ها بدون `ORDERPRO_ENGAGEMENT_TEST_SQLSERVER` رد می‌شوند.

Frontend contract: تست‌های `admin-volume-*`، `engagement-discount-pack-roundtrip`، `engagement-discount-form-validation`، وضعیت طرح مشتری و پیشنهاد سبد.

## ۱۰. Migrationهای تاریخی مرتبط

این فایل‌ها بازنویسی نمی‌شوند:

- `20261203114950_AddCartonVolumeDiscountTierFractions`
- `20261205143646_ReplaceDiscountTierFractionBoundsWithDecimalQuantities`
- `20261208160000_AddComboDiscountRules`
- `20261208164739_ReshapeVolumeDiscountTiers`
- `20261227073940_MoveVolumeRulesToIndependentTiers`
- `20261227120000_DeactivateInvalidVolumeSchemes`
- `20261229120000_DropDiscountQuantityUnit`
- `20261229140000_AddDistinctProductBoundsToDiscountTiers`

آخرین Migration فعلی Engagement: `20261229140000_AddDistinctProductBoundsToDiscountTiers`.

## ۱۱. ریسک‌های اجرایی ثبت‌شده در وضعیت اولیه

1. Restore رسمی Backend به منبع NuGet داخلی وابسته است و آن منبع در زمان بررسی در دسترس نبود.
2. `corepack` در PATH نیست.
3. Import/Clone سروری تخفیف وجود ندارد و باید ساخته شود.
4. موتور Volume فعلی `MinimumCartAmount` را اعمال نمی‌کند؛ مدل جدید باید این استثنا را بردارد.
5. Combo فعلی و Volume فعلی دو قرارداد Admin و دو مسیر ارزیابی دارند.
6. تا پیش از موفقیت تست جایگزینی، ستون‌ها و کد قدیمی حذف نمی‌شوند.

## ۱۲. نتیجه فاز صفر

وضعیت هر دو پروژه تمیز است. وابستگی‌های مدل حجمی و ترکیبی از انواع Product، Cart، Payment و Coupon تفکیک شد. مبنای پیاده‌سازی، حفظ `DiscountCategory.Volume` به‌عنوان شناسه فنی مدل واحد «تخفیف پلکانی» و حذف مدل مستقل Combo پس از انتقال و تست برابری است.

</div>
