# ممیزی DataImport

مالکیت قابل مشاهده در محدوده استخراج و اعمال batch با PublicApi مشتری و کاتالوگ است. نقطه نمونه برای بررسی دستی [ApplyImportJob.cs](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Apply/ApplyImportJob.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 3 پروژه و 91 فایل C# در اسکن، شامل 6 فایل handler و 0 پروژه تست مختص ماژول.
- DbContext: [DataImportDbContext.cs](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Database/DataImportDbContext.cs>).
- تعریف Job/Worker: [ApplyImportJob.cs](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Apply/ApplyImportJob.cs>)، [ExtractEtlJob.cs](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Extract/ExtractEtlJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: یال صریح شناسایی نشد.

## مراجع پروژه

- [OrderPro.Modules.DataImport.Application.csproj](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Application/OrderPro.Modules.DataImport.Application.csproj>)
- [OrderPro.Modules.DataImport.Domain.csproj](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Domain/OrderPro.Modules.DataImport.Domain.csproj>)
- [OrderPro.Modules.DataImport.Infrastructure.csproj](<../../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/OrderPro.Modules.DataImport.Infrastructure.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi
- [OP-ARCH-007](../13-Findings-Register.md#op-arch-007) · پوشش ناقص و فیلتر در سطح type در آزمون مرز ماژول
- [OP-ARCH-013](../13-Findings-Register.md#op-arch-013) · بازیابی claim واردات پس از ثبت اثر در ماژول مقصد

## محدوده بررسی تکمیلی

مالکیت retry، داده‌های نیمه‌اعمال‌شده و reconciliation. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. ثبت host و مسیر job شاهد فعال بودن ماژول است. ترکیب پروژه به صورت Domain/Application/Infrastructure با نیاز کاری ارزیابی شده است.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
