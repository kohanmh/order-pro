# ممیزی SalesAi

مالکیت قابل مشاهده در محدوده policy فروش و سرویس‌های پیشنهاد است. نقطه نمونه برای بررسی دستی [SalesAiModule.cs](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/SalesAiModule.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 8 پروژه و 285 فایل C# در اسکن، شامل 48 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [SalesAiDbContext.cs](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/Database/SalesAiDbContext.cs>).
- تعریف Job/Worker: شناسایی نشد.
- مصرف‌کنندگان منتشرشده در graph: یال صریح شناسایی نشد.

## مراجع پروژه

- [OrderPro.Modules.SalesAi.Application.csproj](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Application/OrderPro.Modules.SalesAi.Application.csproj>)
- [OrderPro.Modules.SalesAi.Domain.csproj](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Domain/OrderPro.Modules.SalesAi.Domain.csproj>)
- [OrderPro.Modules.SalesAi.Infrastructure.csproj](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/OrderPro.Modules.SalesAi.Infrastructure.csproj>)
- [OrderPro.Modules.SalesAi.Presentation.csproj](<../../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Presentation/OrderPro.Modules.SalesAi.Presentation.csproj>)
- [OrderPro.Modules.SalesAi.ArchitectureTests.csproj](<../../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ArchitectureTests/OrderPro.Modules.SalesAi.ArchitectureTests.csproj>)
- [OrderPro.Modules.SalesAi.ContractTests.csproj](<../../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ContractTests/OrderPro.Modules.SalesAi.ContractTests.csproj>)
- [OrderPro.Modules.SalesAi.IntegrationTests.csproj](<../../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.IntegrationTests/OrderPro.Modules.SalesAi.IntegrationTests.csproj>)
- [OrderPro.Modules.SalesAi.UnitTests.csproj](<../../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.UnitTests/OrderPro.Modules.SalesAi.UnitTests.csproj>)

## یافته‌های مرتبط

در نمونه بررسی‌شده یافته مستقل ثبت نشد. دامنه شواهد محدود است.

## محدوده بررسی تکمیلی

اختیار تصمیم و منبع داده مجاز. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
