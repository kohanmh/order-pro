# کارت امتیاز معماری

مقیاس ۰ تا ۱۰. ۹ ساختار صریح منطبق در شواهد بررسی‌شده، ۸ ساختار قابل ردیابی با دامنه اثبات محدود، ۷ سازوکار موجود با شکاف مشهود، ۶ شکست مستند یک مرز مالکیت، ۵ نقص کنترل در یک مسیر بررسی‌شده، ۴ شکاف زیرساخت تست ماژول. N/A شواهد ناکافی برای امتیاز است. اعداد فقط جنبه‌ای را که دلیل آن آمده اندازه می‌گیرند و میانگین‌گیری نشده‌اند.

## Assistant

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Assistant.Infrastructure.csproj](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/OrderPro.Modules.Assistant.Infrastructure.csproj>) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 25 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [AssistantDbContext.cs](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/Database/AssistantDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 8 | قواعد repo و structure مقایسه شده‌اند.  |

## Catalog

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Catalog.Infrastructure.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/OrderPro.Modules.Catalog.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 8 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 81 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [CatalogDbContext.cs](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Database/CatalogDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. [OP-ARCH-010](13-Findings-Register.md#op-arch-010) |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)، [OP-ARCH-004](13-Findings-Register.md#op-arch-004)، [OP-ARCH-010](13-Findings-Register.md#op-arch-010) |

## Customers

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Customers.Infrastructure.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj>) |
| Module Independence | 6 | تعداد 2 یال قراردادی صریح. SQL خارجی در ماتریس ثبت شده است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 86 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 6 | DbContext جدا در [CustomersDbContext.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Database/CustomersDbContext.cs>) و SQL خارجی در ماتریس. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 6 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)، [OP-ARCH-004](13-Findings-Register.md#op-arch-004)، [OP-ARCH-006](13-Findings-Register.md#op-arch-006)، [OP-ARCH-012](13-Findings-Register.md#op-arch-012) |

## DataImport

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 8 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.DataImport.Infrastructure.csproj](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/OrderPro.Modules.DataImport.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 3 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 6 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [DataImportDbContext.cs](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Database/DataImportDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 4 | 0 پروژه تست مختص ماژول. [OP-ARCH-007](13-Findings-Register.md#op-arch-007) |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-004](13-Findings-Register.md#op-arch-004)، [OP-ARCH-007](13-Findings-Register.md#op-arch-007)، [OP-ARCH-013](13-Findings-Register.md#op-arch-013) |

## Engagement

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Engagement.Infrastructure.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/OrderPro.Modules.Engagement.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 2 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 54 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [EngagementDbContext.cs](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/Database/EngagementDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-004](13-Findings-Register.md#op-arch-004) |

## FieldSales

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.FieldSales.Infrastructure.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/OrderPro.Modules.FieldSales.Infrastructure.csproj>) |
| Module Independence | 6 | تعداد 0 یال قراردادی صریح. SQL خارجی در ماتریس ثبت شده است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | 7 | [OP-ARCH-003](13-Findings-Register.md#op-arch-003) |
| Persistence | 6 | DbContext جدا در [FieldSalesDbContext.cs](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/Database/FieldSalesDbContext.cs>) و SQL خارجی در ماتریس. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 6 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-003](13-Findings-Register.md#op-arch-003) |

## Finance

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Finance.Infrastructure.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/OrderPro.Modules.Finance.Infrastructure.csproj>) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 50 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [FinanceDbContext.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Database/FinanceDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002) |

## Identity

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 7 | تفکیک projectهای مالک و composition؛ [OP-ARCH-001](13-Findings-Register.md#op-arch-001) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 60 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [IdentityDbContext.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Database/IdentityDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | 5 | [OP-ARCH-001](13-Findings-Register.md#op-arch-001) |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-001](13-Findings-Register.md#op-arch-001)، [OP-ARCH-002](13-Findings-Register.md#op-arch-002) |

## Inventory

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Inventory.Infrastructure.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/OrderPro.Modules.Inventory.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 1 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 43 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [InventoryDbContext.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Database/InventoryDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)، [OP-ARCH-004](13-Findings-Register.md#op-arch-004)، [OP-ARCH-005](13-Findings-Register.md#op-arch-005) |

## MarketingIntel

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.MarketingIntel.Infrastructure.csproj](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/OrderPro.Modules.MarketingIntel.Infrastructure.csproj>) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 108 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [MarketingIntelDbContext.cs](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/Database/MarketingIntelDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 8 | قواعد repo و structure مقایسه شده‌اند.  |

## Notification

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Notification.Infrastructure.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/OrderPro.Modules.Notification.Infrastructure.csproj>) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 6 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [NotificationDbContext.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Database/NotificationDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002) |

## Ordering

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Ordering.Infrastructure.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/OrderPro.Modules.Ordering.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 8 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | 7 | [OP-ARCH-008](13-Findings-Register.md#op-arch-008) |
| Persistence | 8 | DbContext جدا در [OrderingDbContext.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Database/OrderingDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-003](13-Findings-Register.md#op-arch-003)، [OP-ARCH-004](13-Findings-Register.md#op-arch-004)، [OP-ARCH-008](13-Findings-Register.md#op-arch-008)، [OP-ARCH-009](13-Findings-Register.md#op-arch-009) |

## Pricing

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.Pricing.Infrastructure.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/OrderPro.Modules.Pricing.Infrastructure.csproj>) |
| Module Independence | 8 | تعداد 2 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 47 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [PricingDbContext.cs](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Database/PricingDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 7 | قواعد repo و structure مقایسه شده‌اند. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)، [OP-ARCH-003](13-Findings-Register.md#op-arch-003)، [OP-ARCH-004](13-Findings-Register.md#op-arch-004) |

## SalesAi

| معیار | امتیاز | دلیل |
|---|---:|---|
| Layering | 9 | تفکیک projectهای مالک و composition؛ [OrderPro.Modules.SalesAi.Infrastructure.csproj](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/OrderPro.Modules.SalesAi.Infrastructure.csproj>) |
| Module Independence | 9 | تعداد 0 یال قراردادی صریح. امتیاز فقط برای شواهد ProjectReference است. |
| Domain Modeling | N/A | اسکن Domain کافی برای داوری کامل invariant نیست. |
| SOLID | N/A | مرور همه adapterها و پورت‌ها کامل نشده است. |
| CQRS | N/A | سرشماری 48 فایل handler و شواهد ناکافی برای امتیاز رفتاری. |
| Persistence | 8 | DbContext جدا در [SalesAiDbContext.cs](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/Database/SalesAiDbContext.cs>)؛ امتیاز ساختار استاتیک persistence. |
| Security | N/A | پوشش کامل مجوز و scope انجام نشده است. |
| Testability | 8 | 4 پروژه تست مختص ماژول. پوشش رفتاری هر workflow تأیید نشده است. |
| Maintainability | N/A | میزان تغییرپذیری و duplication معنایی کامل بررسی نشده است. |
| Architectural Consistency | 8 | قواعد repo و structure مقایسه شده‌اند.  |
