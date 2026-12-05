# ممیزی MarketingIntel

مالکیت قابل مشاهده در محدوده کمپین، audience و outcome است. نقطه نمونه برای بررسی دستی [MarketingIntelModule.cs](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/MarketingIntelModule.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 8 پروژه و 589 فایل C# در اسکن، شامل 108 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [MarketingIntelDbContext.cs](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/Database/MarketingIntelDbContext.cs>).
- تعریف Job/Worker: شناسایی نشد.
- مصرف‌کنندگان منتشرشده در graph: یال صریح شناسایی نشد.

## مراجع پروژه

- [OrderPro.Modules.MarketingIntel.Application.csproj](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Application/OrderPro.Modules.MarketingIntel.Application.csproj>)
- [OrderPro.Modules.MarketingIntel.Domain.csproj](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Domain/OrderPro.Modules.MarketingIntel.Domain.csproj>)
- [OrderPro.Modules.MarketingIntel.Infrastructure.csproj](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/OrderPro.Modules.MarketingIntel.Infrastructure.csproj>)
- [OrderPro.Modules.MarketingIntel.Presentation.csproj](<../../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/OrderPro.Modules.MarketingIntel.Presentation.csproj>)
- [OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj](<../../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ArchitectureTests/OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj>)
- [OrderPro.Modules.MarketingIntel.ContractTests.csproj](<../../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ContractTests/OrderPro.Modules.MarketingIntel.ContractTests.csproj>)
- [OrderPro.Modules.MarketingIntel.IntegrationTests.csproj](<../../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.IntegrationTests/OrderPro.Modules.MarketingIntel.IntegrationTests.csproj>)
- [OrderPro.Modules.MarketingIntel.UnitTests.csproj](<../../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.UnitTests/OrderPro.Modules.MarketingIntel.UnitTests.csproj>)

## یافته‌های مرتبط

در نمونه بررسی‌شده یافته مستقل ثبت نشد. دامنه شواهد محدود است.

## محدوده بررسی تکمیلی

مالکیت داده کمپین و policy ارسال. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
