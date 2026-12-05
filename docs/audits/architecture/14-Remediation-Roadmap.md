# نقشه راه اصلاح

P0 قطعی ثبت نشده است. ابتدا P1 مربوط به سطح endpoint و از دست رفتن پردازش پیام انجام شود. رفع failure تست و محدودیت CI می‌تواند موازی پیش برود. تغییر قرارداد read بعد از تعیین semantics و تأیید ADR اجرا شود.

## TASK-01 · P1

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-001](13-Findings-Register.md#op-arch-001) · عملیات تشخیصی رمزنگاری در انتشار API |
| پروژه‌های متأثر | OrderPro.Modules.Identity.Presentation |
| تصمیم لازم | 06-api، مجوز پیش‌فرض و مسئولیت Presentation |
| روش | حذف آن از کاتالوگ endpointهای منتشرشده |
| پذیرش | فهرست endpointهای host در پیکربندی انتشار فاقد عملیات تشخیصی باشد. |
| تست لازم | کاتالوگ endpoint |
| وابستگی | — |
| تلاش و ریسک rollout | کم؛ کم، مصرف‌کننده داخلی احتمالی بررسی شود |

## TASK-02 · P1

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-002](13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده |
| پروژه‌های متأثر | OrderPro.Modules.Finance.Infrastructure، ماژول‌های دارای job قدیمی |
| تصمیم لازم | 08-integration-events و ADR 0001، تحویل قابل بازیابی |
| روش | تعریف retry محدود، زمان تلاش بعدی و وضعیت قرنطینه قابل replay |
| پذیرش | شکست گذرا دوباره پردازش شود و شکست پایدار با دلیل در وضعیت قابل مشاهده قرار گیرد. |
| تست لازم | شکست گذرا، permanent و replay |
| وابستگی | OP-ARCH-005 |
| تلاش و ریسک rollout | زیاد؛ زیاد، replay تاریخی ممکن است اثر تکراری داشته باشد |

## TASK-03 · P1

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-003](13-Findings-Register.md#op-arch-003) · خواندن جداول مالک ماژول دیگر در FieldSales |
| پروژه‌های متأثر | OrderPro.Modules.FieldSales.Application |
| تصمیم لازم | 02-modules، 07-database و ADR 0001 |
| روش | واکشی دسته‌ای با قرارداد مالک یا projection محلی با مالکیت و تازگی تعریف‌شده |
| پذیرش | تست قرارداد خروجی و کنترل SQL مرز schema هر دو مسیر را پوشش دهد. |
| تست لازم | برابری خروجی و کنترل مرز SQL |
| وابستگی | OP-ARCH-004 |
| تلاش و ریسک rollout | متوسط؛ متوسط، ترتیب، تازگی و فیلترها باید ثابت بمانند |

## TASK-04 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-004](13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi |
| پروژه‌های متأثر | OrderPro.Modules.Catalog.Application |
| تصمیم لازم | 00-core و 02-modules، فهرست کانال‌ها فقط HTTP و Integration Events را تعریف کرده است |
| روش | تصویب ADR برای قراردادهای درون‌پردازه‌ای با مالک، سطح دسترسی و سیاست تراکنش |
| پذیرش | ADR، قواعد و آزمون معماری بر سر مجاز بودن هر نوع قرارداد هم‌نظر شوند. |
| تست لازم | مرز ProjectReference و قرارداد API |
| وابستگی | — |
| تلاش و ریسک rollout | متوسط؛ متوسط، رفتار و latency قراردادهای پرترافیک |

## TASK-05 · P1

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-005](13-Findings-Register.md#op-arch-005) · فاصله تراکنشی میان اثر handler و ثبت رسید |
| پروژه‌های متأثر | OrderPro.Modules.Inventory.Infrastructure |
| تصمیم لازم | 08-integration-events، پردازش at-least-once |
| روش | برای اثر محلی از transaction مشترک و برای اثر broker از شناسه ثابت و dedup مقصد استفاده شود |
| پذیرش | تست قطع پردازش قبل و بعد از رسید و تحویل تکراری، اثر کسب‌وکار تکراری نداشته باشد. |
| تست لازم | دوباره‌تحویل و قطع بین اثر و receipt |
| وابستگی | — |
| تلاش و ریسک rollout | زیاد؛ زیاد، اصلاح باید با retry هماهنگ شود |

## TASK-06 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-006](13-Findings-Register.md#op-arch-006) · SQL مربوط به Identity در decorator ماژول Customers |
| پروژه‌های متأثر | OrderPro.Modules.Customers.Infrastructure |
| تصمیم لازم | 02-modules و 08-integration-events، مالکیت schema |
| روش | تعیین وضعیت کد Outbox Customers و حذف مسیر متروک یا اصلاح schema پیش از استفاده |
| پذیرش | هیچ SQL برون‌ماژولی از decorator Customers عبور نکند. |
| تست لازم | composition و schema |
| وابستگی | OP-ARCH-002 |
| تلاش و ریسک rollout | کم؛ کم تا متوسط بسته به استفاده بیرونی |

## TASK-07 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-007](13-Findings-Register.md#op-arch-007) · پوشش ناقص و فیلتر در سطح type در آزمون مرز ماژول |
| پروژه‌های متأثر | OrderPro.ArchitectureTests |
| تصمیم لازم | 09-testing و ADR 0001، enforce کردن مرزها |
| روش | استخراج فهرست از project graph و ارزیابی هر edge |
| پذیرش | fixture ناسازگار fail شود و DataImport در مرز سراسری لحاظ شود. |
| تست لازم | fixture معماری |
| وابستگی | OP-ARCH-004 |
| تلاش و ریسک rollout | متوسط؛ کم |

## TASK-08 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-008](13-Findings-Register.md#op-arch-008) · چند مرحله سازگاری در یک handler طولانی Checkout |
| پروژه‌های متأثر | OrderPro.Modules.Ordering.Application |
| تصمیم لازم | 04-application، تمرکز handler بر orchestration قابل آزمون |
| روش | حفظ Checkout به‌عنوان مالک flow و جداسازی مراحل با نتایج مشخص با استفاده از CheckoutWorkflow موجود |
| پذیرش | آزمون replay، شکست رزرو، شکست commit و بازیابی در مرزهای قبلی عبور کند. |
| تست لازم | Checkout replay و compensation |
| وابستگی | — |
| تلاش و ریسک rollout | متوسط؛ زیاد، سازگاری replay و تخفیف |

## TASK-09 · P3

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-009](13-Findings-Register.md#op-arch-009) · نوع OrderSagaDbContext بدون مدل یا DbContext |
| پروژه‌های متأثر | OrderPro.Modules.Ordering.Infrastructure |
| تصمیم لازم | 01-architecture، DbContext و مالکیت روشن |
| روش | حذف پس از بررسی هر مصرف‌کننده خارج solution |
| پذیرش | جست‌وجوی مرجع و build تأیید کند که کد قابل حذف است. |
| تست لازم | build و جست‌وجوی مصرف |
| وابستگی | — |
| تلاش و ریسک rollout | کم؛ کم |

## TASK-10 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-010](13-Findings-Register.md#op-arch-010) · شکست قرارداد SQL فهرست عمومی برند |
| پروژه‌های متأثر | OrderPro.Modules.Catalog.UnitTests |
| تصمیم لازم | 09-testing، قراردادهای فعال |
| روش | مقایسه تست و SQL با تصمیم Product و افزودن assertion رفتاری |
| پذیرش | تست ترتیب و active-only رفتار مصوب را پوشش دهد و suite سبز شود. |
| تست لازم | رفتار فهرست برند |
| وابستگی | — |
| تلاش و ریسک rollout | کم؛ متوسط، ترتیب خروجی API ممکن است قرارداد کلاینت باشد |

## TASK-11 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-011](13-Findings-Register.md#op-arch-011) · پوشش محدود migration در host |
| پروژه‌های متأثر | OrderPro.Api |
| تصمیم لازم | 07-database و فرایند استقرار ثبت‌شده در runbook |
| روش | ثبت و گیت کردن مرحله مستقل migration در شواهد استقرار |
| پذیرش | pipeline شاهد اجرای migrationهای مصوب و تاریخچه مطابق نسخه را ارائه کند. |
| تست لازم | migration روی fixture و preflight |
| وابستگی | — |
| تلاش و ریسک rollout | متوسط؛ زیاد، migrationهای حذف جدول نیازمند بررسی داده‌اند |

## TASK-12 · P3

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-012](13-Findings-Register.md#op-arch-012) · ابهام در قاعده جهت وابستگی composition ماژول |
| پروژه‌های متأثر | OrderPro.Modules.Customers.Infrastructure |
| تصمیم لازم | 01-architecture جهت وابستگی لایه‌ها را به داخل تعریف می‌کند و 05-infrastructure ثبت Presentation در composition ماژول را مقرر کرده است. |
| روش | تفکیک قواعد composition مجاز از dependencyهای business و enforce کردن آن در CI |
| پذیرش | قواعد و تست‌ها ثبت endpoint را مجاز بدانند و فراخوانی business از adapterهای بیرونی را محدود کنند. |
| تست لازم | fixture برای edge ثبت endpoint |
| وابستگی | OP-ARCH-007 |
| تلاش و ریسک rollout | کم؛ کم در صورت مستندسازی |

## TASK-13 · P2

| مشخصه | برنامه |
|---|---|
| یافته و محدوده | [OP-ARCH-013](13-Findings-Register.md#op-arch-013) · بازیابی claim واردات پس از ثبت اثر در ماژول مقصد |
| پروژه‌های متأثر | OrderPro.Modules.DataImport.Infrastructure |
| تصمیم لازم | 02-modules، تراکنش مستقل و idempotency لازم در handoff |
| روش | مستند کردن کلید idempotency هر applicator و کنترل آن در مقصد |
| پذیرش | تست قطع پردازش پس از commit مقصد و قبل از ثبت نتیجه، اثر را بدون تکرار مخرب بازیابی کند. |
| تست لازم | شکست پس از commit مقصد و بازیابی claim |
| وابستگی | OP-ARCH-005 |
| تلاش و ریسک rollout | متوسط؛ متوسط، replay ممکن است با داده قدیمی برخورد کند |

اقدام سریع شامل endpoint تشخیصی، بررسی قرارداد Catalog و کلاس تهی است. تغییرات عمده شامل retry، idempotency و انتقال خواندن cross-schema هستند.
