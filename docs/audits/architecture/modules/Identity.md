# ممیزی Identity

مالکیت قابل مشاهده در محدوده کاربر، هویت و notification contact است. نقطه نمونه برای بررسی دستی [TestEncryption.cs](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/Auth/TestEncryption.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 10 پروژه و 383 فایل C# در اسکن، شامل 60 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [IdentityDbContext.cs](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Database/IdentityDbContext.cs>).
- تعریف Job/Worker: [ProcessOutboxJob.cs](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Outbox/ProcessOutboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.Identity.PublicApi، Customers ← OrderPro.Modules.Identity.IntegrationEvents.

## مراجع پروژه

- [OrderPro.Modules.Identity.Application.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Application/OrderPro.Modules.Identity.Application.csproj>)
- [OrderPro.Modules.Identity.Domain.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/OrderPro.Modules.Identity.Domain.csproj>)
- [OrderPro.Modules.Identity.Infrastructure.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/OrderPro.Modules.Identity.Infrastructure.csproj>)
- [OrderPro.Modules.Identity.IntegrationEvents.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/OrderPro.Modules.Identity.IntegrationEvents.csproj>)
- [OrderPro.Modules.Identity.Presentation.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/OrderPro.Modules.Identity.Presentation.csproj>)
- [OrderPro.Modules.Identity.PublicApi.csproj](<../../../../src/Modules/Identity/src/OrderPro.Modules.Identity.PublicApi/OrderPro.Modules.Identity.PublicApi.csproj>)
- [OrderPro.Modules.Identity.ArchitectureTests.csproj](<../../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ArchitectureTests/OrderPro.Modules.Identity.ArchitectureTests.csproj>)
- [OrderPro.Modules.Identity.ContractTests.csproj](<../../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ContractTests/OrderPro.Modules.Identity.ContractTests.csproj>)
- [OrderPro.Modules.Identity.IntegrationTests.csproj](<../../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.IntegrationTests/OrderPro.Modules.Identity.IntegrationTests.csproj>)
- [OrderPro.Modules.Identity.UnitTests.csproj](<../../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.UnitTests/OrderPro.Modules.Identity.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-001](../13-Findings-Register.md#op-arch-001) · عملیات تشخیصی رمزنگاری در انتشار API
- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده

## محدوده بررسی تکمیلی

طبقه‌بندی عملیات عمومی و کنترل‌های caller. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
