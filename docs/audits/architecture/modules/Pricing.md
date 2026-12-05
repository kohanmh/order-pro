# ممیزی Pricing

مالکیت قابل مشاهده در محدوده قیمت، vendor offering و lookup است. نقطه نمونه برای بررسی دستی [PricingModule.cs](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/PricingModule.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 10 پروژه و 299 فایل C# در اسکن، شامل 47 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [PricingDbContext.cs](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Database/PricingDbContext.cs>).
- تعریف Job/Worker: [ProcessOutboxJob.cs](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Outbox/ProcessOutboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.Pricing.PublicApi، Catalog ← OrderPro.Modules.Pricing.IntegrationEvents، Customers ← OrderPro.Modules.Pricing.PublicApi، DataImport ← OrderPro.Modules.Pricing.PublicApi، Engagement ← OrderPro.Modules.Pricing.PublicApi، Ordering ← OrderPro.Modules.Pricing.PublicApi.

## مراجع پروژه

- [OrderPro.Modules.Pricing.Application.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Application/OrderPro.Modules.Pricing.Application.csproj>)
- [OrderPro.Modules.Pricing.Domain.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Domain/OrderPro.Modules.Pricing.Domain.csproj>)
- [OrderPro.Modules.Pricing.Infrastructure.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/OrderPro.Modules.Pricing.Infrastructure.csproj>)
- [OrderPro.Modules.Pricing.IntegrationEvents.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.IntegrationEvents/OrderPro.Modules.Pricing.IntegrationEvents.csproj>)
- [OrderPro.Modules.Pricing.Presentation.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Presentation/OrderPro.Modules.Pricing.Presentation.csproj>)
- [OrderPro.Modules.Pricing.PublicApi.csproj](<../../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.PublicApi/OrderPro.Modules.Pricing.PublicApi.csproj>)
- [OrderPro.Modules.Pricing.ArchitectureTests.csproj](<../../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ArchitectureTests/OrderPro.Modules.Pricing.ArchitectureTests.csproj>)
- [OrderPro.Modules.Pricing.ContractTests.csproj](<../../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ContractTests/OrderPro.Modules.Pricing.ContractTests.csproj>)
- [OrderPro.Modules.Pricing.IntegrationTests.csproj](<../../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.IntegrationTests/OrderPro.Modules.Pricing.IntegrationTests.csproj>)
- [OrderPro.Modules.Pricing.UnitTests.csproj](<../../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/OrderPro.Modules.Pricing.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده
- [OP-ARCH-003](../13-Findings-Register.md#op-arch-003) · خواندن جداول مالک ماژول دیگر در FieldSales
- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi

## محدوده بررسی تکمیلی

مرز داده تجاری و شرایط تغییر قیمت. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
