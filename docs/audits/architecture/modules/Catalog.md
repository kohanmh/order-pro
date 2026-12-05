# ممیزی Catalog

مالکیت قابل مشاهده در محدوده محصول، برند و storefront است. نقطه نمونه برای بررسی دستی [GetBrandsOrderingContractTests.cs](<../../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/Brands/GetBrandsOrderingContractTests.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 512 فایل C# در اسکن، شامل 81 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [CatalogDbContext.cs](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Database/CatalogDbContext.cs>).
- تعریف Job/Worker: [ProcessInboxJob.cs](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Inbox/ProcessInboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: DataImport ← OrderPro.Modules.Catalog.PublicApi، Ordering ← OrderPro.Modules.Catalog.PublicApi، Pricing ← OrderPro.Modules.Catalog.PublicApi.

## مراجع پروژه

- [OrderPro.Modules.Catalog.Application.csproj](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/OrderPro.Modules.Catalog.Application.csproj>)
- [OrderPro.Modules.Catalog.Domain.csproj](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Domain/OrderPro.Modules.Catalog.Domain.csproj>)
- [OrderPro.Modules.Catalog.Infrastructure.csproj](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/OrderPro.Modules.Catalog.Infrastructure.csproj>)
- [OrderPro.Modules.Catalog.Presentation.csproj](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Presentation/OrderPro.Modules.Catalog.Presentation.csproj>)
- [OrderPro.Modules.Catalog.PublicApi.csproj](<../../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.PublicApi/OrderPro.Modules.Catalog.PublicApi.csproj>)
- [OrderPro.Modules.Catalog.ArchitectureTests.csproj](<../../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ArchitectureTests/OrderPro.Modules.Catalog.ArchitectureTests.csproj>)
- [OrderPro.Modules.Catalog.ContractTests.csproj](<../../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ContractTests/OrderPro.Modules.Catalog.ContractTests.csproj>)
- [OrderPro.Modules.Catalog.IntegrationTests.csproj](<../../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.IntegrationTests/OrderPro.Modules.Catalog.IntegrationTests.csproj>)
- [OrderPro.Modules.Catalog.UnitTests.csproj](<../../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/OrderPro.Modules.Catalog.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده
- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi
- [OP-ARCH-010](../13-Findings-Register.md#op-arch-010) · شکست قرارداد SQL فهرست عمومی برند

## محدوده بررسی تکمیلی

قرارداد مرتب‌سازی و فیلتر برند، مالکیت ملاحظات storefront. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
