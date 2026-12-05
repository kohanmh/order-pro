# ممیزی Assistant

مالکیت قابل مشاهده در محدوده گفت‌وگو، ابزارها، LLM و retention است. نقطه نمونه برای بررسی دستی [Conversation.cs](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Domain/Conversations/Conversation.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 8 پروژه و 188 فایل C# در اسکن، شامل 25 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [AssistantDbContext.cs](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/Database/AssistantDbContext.cs>).
- تعریف Job/Worker: [AssistantRetentionJob.cs](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/Jobs/AssistantRetentionJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: یال صریح شناسایی نشد.

## مراجع پروژه

- [OrderPro.Modules.Assistant.Application.csproj](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/OrderPro.Modules.Assistant.Application.csproj>)
- [OrderPro.Modules.Assistant.Domain.csproj](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Domain/OrderPro.Modules.Assistant.Domain.csproj>)
- [OrderPro.Modules.Assistant.Infrastructure.csproj](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/OrderPro.Modules.Assistant.Infrastructure.csproj>)
- [OrderPro.Modules.Assistant.Presentation.csproj](<../../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/OrderPro.Modules.Assistant.Presentation.csproj>)
- [OrderPro.Modules.Assistant.ArchitectureTests.csproj](<../../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ArchitectureTests/OrderPro.Modules.Assistant.ArchitectureTests.csproj>)
- [OrderPro.Modules.Assistant.ContractTests.csproj](<../../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ContractTests/OrderPro.Modules.Assistant.ContractTests.csproj>)
- [OrderPro.Modules.Assistant.IntegrationTests.csproj](<../../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.IntegrationTests/OrderPro.Modules.Assistant.IntegrationTests.csproj>)
- [OrderPro.Modules.Assistant.UnitTests.csproj](<../../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/OrderPro.Modules.Assistant.UnitTests.csproj>)

## یافته‌های مرتبط

در نمونه بررسی‌شده یافته مستقل ثبت نشد. دامنه شواهد محدود است.

## محدوده بررسی تکمیلی

مرور اختیار tool و نگهداری conversation. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
