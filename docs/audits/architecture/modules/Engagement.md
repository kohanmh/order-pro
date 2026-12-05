# ممیزی Engagement

مالکیت قابل مشاهده در محدوده تخفیف و promotion، رزرو در Checkout است. نقطه نمونه برای بررسی دستی [Discount.cs](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Domain/Discounts/Discount.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 357 فایل C# در اسکن، شامل 54 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [EngagementDbContext.cs](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/Database/EngagementDbContext.cs>).
- تعریف Job/Worker: شناسایی نشد.
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.Engagement.PublicApi، Ordering ← OrderPro.Modules.Engagement.PublicApi.

## مراجع پروژه

- [OrderPro.Modules.Engagement.Application.csproj](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Application/OrderPro.Modules.Engagement.Application.csproj>)
- [OrderPro.Modules.Engagement.Domain.csproj](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Domain/OrderPro.Modules.Engagement.Domain.csproj>)
- [OrderPro.Modules.Engagement.Infrastructure.csproj](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/OrderPro.Modules.Engagement.Infrastructure.csproj>)
- [OrderPro.Modules.Engagement.Presentation.csproj](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/OrderPro.Modules.Engagement.Presentation.csproj>)
- [OrderPro.Modules.Engagement.PublicApi.csproj](<../../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.PublicApi/OrderPro.Modules.Engagement.PublicApi.csproj>)
- [OrderPro.Modules.Engagement.ArchitectureTests.csproj](<../../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ArchitectureTests/OrderPro.Modules.Engagement.ArchitectureTests.csproj>)
- [OrderPro.Modules.Engagement.ContractTests.csproj](<../../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ContractTests/OrderPro.Modules.Engagement.ContractTests.csproj>)
- [OrderPro.Modules.Engagement.IntegrationTests.csproj](<../../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.IntegrationTests/OrderPro.Modules.Engagement.IntegrationTests.csproj>)
- [OrderPro.Modules.Engagement.UnitTests.csproj](<../../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/OrderPro.Modules.Engagement.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi

## محدوده بررسی تکمیلی

semantics رزرو، مصرف و release در مرز Ordering. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
