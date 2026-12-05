# ممیزی Finance

مالکیت قابل مشاهده در محدوده صورتحساب، کیف پول و انتقال رویداد است. نقطه نمونه برای بررسی دستی [ProcessOutboxJob.cs](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 273 فایل C# در اسکن، شامل 50 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [FinanceDbContext.cs](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Database/FinanceDbContext.cs>).
- تعریف Job/Worker: [ProcessInboxJob.cs](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Inbox/ProcessInboxJob.cs>)، [ProcessOutboxJob.cs](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Ordering ← OrderPro.Modules.Finance.IntegrationEvents.

## مراجع پروژه

- [OrderPro.Modules.Finance.Application.csproj](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Application/OrderPro.Modules.Finance.Application.csproj>)
- [OrderPro.Modules.Finance.Domain.csproj](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Domain/OrderPro.Modules.Finance.Domain.csproj>)
- [OrderPro.Modules.Finance.Infrastructure.csproj](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/OrderPro.Modules.Finance.Infrastructure.csproj>)
- [OrderPro.Modules.Finance.IntegrationEvents.csproj](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.IntegrationEvents/OrderPro.Modules.Finance.IntegrationEvents.csproj>)
- [OrderPro.Modules.Finance.Presentation.csproj](<../../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Presentation/OrderPro.Modules.Finance.Presentation.csproj>)
- [OrderPro.Modules.Finance.ArchitectureTests.csproj](<../../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ArchitectureTests/OrderPro.Modules.Finance.ArchitectureTests.csproj>)
- [OrderPro.Modules.Finance.ContractTests.csproj](<../../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ContractTests/OrderPro.Modules.Finance.ContractTests.csproj>)
- [OrderPro.Modules.Finance.IntegrationTests.csproj](<../../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.IntegrationTests/OrderPro.Modules.Finance.IntegrationTests.csproj>)
- [OrderPro.Modules.Finance.UnitTests.csproj](<../../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.UnitTests/OrderPro.Modules.Finance.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده

## محدوده بررسی تکمیلی

تطبیق اثر مالی با retry و replay. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
