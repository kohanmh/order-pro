# ممیزی Customers

مالکیت قابل مشاهده در محدوده مشتری، فروشگاه و وابستگی‌های Pricing/Ordering است. نقطه نمونه برای بررسی دستی [CustomersModule.cs](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/CustomersModule.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 10 پروژه و 472 فایل C# در اسکن، شامل 86 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [CustomersDbContext.cs](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Database/CustomersDbContext.cs>).
- تعریف Job/Worker: [ProcessInboxJob.cs](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Inbox/ProcessInboxJob.cs>)، [ProcessOutboxJob.cs](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Outbox/ProcessOutboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.Customers.PublicApi، DataImport ← OrderPro.Modules.Customers.PublicApi، Engagement ← OrderPro.Modules.Customers.PublicApi، Inventory ← OrderPro.Modules.Customers.PublicApi، Ordering ← OrderPro.Modules.Customers.PublicApi، Pricing ← OrderPro.Modules.Customers.PublicApi.

## مراجع پروژه

- [OrderPro.Modules.Customers.Application.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Application/OrderPro.Modules.Customers.Application.csproj>)
- [OrderPro.Modules.Customers.Domain.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/OrderPro.Modules.Customers.Domain.csproj>)
- [OrderPro.Modules.Customers.Infrastructure.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj>)
- [OrderPro.Modules.Customers.IntegrationEvents.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/OrderPro.Modules.Customers.IntegrationEvents.csproj>)
- [OrderPro.Modules.Customers.Presentation.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/OrderPro.Modules.Customers.Presentation.csproj>)
- [OrderPro.Modules.Customers.PublicApi.csproj](<../../../../src/Modules/Customers/src/OrderPro.Modules.Customers.PublicApi/OrderPro.Modules.Customers.PublicApi.csproj>)
- [OrderPro.Modules.Customers.ArchitectureTests.csproj](<../../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ArchitectureTests/OrderPro.Modules.Customers.ArchitectureTests.csproj>)
- [OrderPro.Modules.Customers.ContractTests.csproj](<../../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ContractTests/OrderPro.Modules.Customers.ContractTests.csproj>)
- [OrderPro.Modules.Customers.IntegrationTests.csproj](<../../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/OrderPro.Modules.Customers.IntegrationTests.csproj>)
- [OrderPro.Modules.Customers.UnitTests.csproj](<../../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.UnitTests/OrderPro.Modules.Customers.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده
- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi
- [OP-ARCH-006](../13-Findings-Register.md#op-arch-006) · SQL مربوط به Identity در decorator ماژول Customers
- [OP-ARCH-012](../13-Findings-Register.md#op-arch-012) · ابهام در قاعده جهت وابستگی composition ماژول

## محدوده بررسی تکمیلی

تعریف مرز مالکیت فروشگاه و فعال بودن Outbox. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
