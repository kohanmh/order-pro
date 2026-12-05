# ممیزی FieldSales

مالکیت قابل مشاهده در محدوده ویزیت، مسیر فروش و ترکیب timeline است. نقطه نمونه برای بررسی دستی [GetVisitActivitiesQueryHandler.cs](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/Visits/Queries/GetVisitActivities/GetVisitActivitiesQueryHandler.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 337 فایل C# در اسکن، شامل 57 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [FieldSalesDbContext.cs](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/Database/FieldSalesDbContext.cs>).
- تعریف Job/Worker: [VisitorGpsReminderJob.cs](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/Notifications/VisitorGpsReminderJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Catalog ← OrderPro.Modules.FieldSales.PublicApi.

## مراجع پروژه

- [OrderPro.Modules.FieldSales.Application.csproj](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/OrderPro.Modules.FieldSales.Application.csproj>)
- [OrderPro.Modules.FieldSales.Domain.csproj](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Domain/OrderPro.Modules.FieldSales.Domain.csproj>)
- [OrderPro.Modules.FieldSales.Infrastructure.csproj](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/OrderPro.Modules.FieldSales.Infrastructure.csproj>)
- [OrderPro.Modules.FieldSales.Presentation.csproj](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Presentation/OrderPro.Modules.FieldSales.Presentation.csproj>)
- [OrderPro.Modules.FieldSales.PublicApi.csproj](<../../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.PublicApi/OrderPro.Modules.FieldSales.PublicApi.csproj>)
- [OrderPro.Modules.FieldSales.ArchitectureTests.csproj](<../../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ArchitectureTests/OrderPro.Modules.FieldSales.ArchitectureTests.csproj>)
- [OrderPro.Modules.FieldSales.ContractTests.csproj](<../../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ContractTests/OrderPro.Modules.FieldSales.ContractTests.csproj>)
- [OrderPro.Modules.FieldSales.IntegrationTests.csproj](<../../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.IntegrationTests/OrderPro.Modules.FieldSales.IntegrationTests.csproj>)
- [OrderPro.Modules.FieldSales.UnitTests.csproj](<../../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.UnitTests/OrderPro.Modules.FieldSales.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-003](../13-Findings-Register.md#op-arch-003) · خواندن جداول مالک ماژول دیگر در FieldSales

## محدوده بررسی تکمیلی

مجاز بودن read model و SLA تازگی. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
