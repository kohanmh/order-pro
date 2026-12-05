# ممیزی Inventory

مالکیت قابل مشاهده در محدوده انبار، رزرو و مصرف پیام است. نقطه نمونه برای بررسی دستی [InventoryModule.cs](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/InventoryModule.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 10 پروژه و 261 فایل C# در اسکن، شامل 43 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [InventoryDbContext.cs](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Database/InventoryDbContext.cs>).
- تعریف Job/Worker: [ProcessInboxJob.cs](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Inbox/ProcessInboxJob.cs>)، [ProcessOutboxJob.cs](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Outbox/ProcessOutboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.Inventory.PublicApi، Ordering ← OrderPro.Modules.Inventory.PublicApi، Ordering ← OrderPro.Modules.Inventory.IntegrationEvents.

## مراجع پروژه

- [OrderPro.Modules.Inventory.Application.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Application/OrderPro.Modules.Inventory.Application.csproj>)
- [OrderPro.Modules.Inventory.Domain.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Domain/OrderPro.Modules.Inventory.Domain.csproj>)
- [OrderPro.Modules.Inventory.Infrastructure.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/OrderPro.Modules.Inventory.Infrastructure.csproj>)
- [OrderPro.Modules.Inventory.IntegrationEvents.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.IntegrationEvents/OrderPro.Modules.Inventory.IntegrationEvents.csproj>)
- [OrderPro.Modules.Inventory.Presentation.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Presentation/OrderPro.Modules.Inventory.Presentation.csproj>)
- [OrderPro.Modules.Inventory.PublicApi.csproj](<../../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.PublicApi/OrderPro.Modules.Inventory.PublicApi.csproj>)
- [OrderPro.Modules.Inventory.ArchitectureTests.csproj](<../../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ArchitectureTests/OrderPro.Modules.Inventory.ArchitectureTests.csproj>)
- [OrderPro.Modules.Inventory.ContractTests.csproj](<../../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ContractTests/OrderPro.Modules.Inventory.ContractTests.csproj>)
- [OrderPro.Modules.Inventory.IntegrationTests.csproj](<../../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.IntegrationTests/OrderPro.Modules.Inventory.IntegrationTests.csproj>)
- [OrderPro.Modules.Inventory.UnitTests.csproj](<../../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/OrderPro.Modules.Inventory.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده
- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi
- [OP-ARCH-005](../13-Findings-Register.md#op-arch-005) · فاصله تراکنشی میان اثر handler و ثبت رسید

## محدوده بررسی تکمیلی

idempotency و ترتیب اثر موجودی. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
