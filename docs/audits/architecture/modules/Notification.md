# ممیزی Notification

مالکیت قابل مشاهده در محدوده پردازش Inbox و ارسال پیام است. نقطه نمونه برای بررسی دستی [ProcessInboxJob.cs](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Inbox/ProcessInboxJob.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 88 فایل C# در اسکن، شامل 6 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [NotificationDbContext.cs](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Database/NotificationDbContext.cs>).
- تعریف Job/Worker: [ProcessDeliveriesJob.cs](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/DeliveryJobs/ProcessDeliveriesJob.cs>)، [ProcessInboxJob.cs](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Inbox/ProcessInboxJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: Ordering ← OrderPro.Modules.Notification.IntegrationEvents.

## مراجع پروژه

- [OrderPro.Modules.Notification.Application.csproj](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Application/OrderPro.Modules.Notification.Application.csproj>)
- [OrderPro.Modules.Notification.Domain.csproj](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Domain/OrderPro.Modules.Notification.Domain.csproj>)
- [OrderPro.Modules.Notification.Infrastructure.csproj](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/OrderPro.Modules.Notification.Infrastructure.csproj>)
- [OrderPro.Modules.Notification.IntegrationEvents.csproj](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.IntegrationEvents/OrderPro.Modules.Notification.IntegrationEvents.csproj>)
- [OrderPro.Modules.Notification.Presentation.csproj](<../../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/OrderPro.Modules.Notification.Presentation.csproj>)
- [OrderPro.Modules.Notification.ArchitectureTests.csproj](<../../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ArchitectureTests/OrderPro.Modules.Notification.ArchitectureTests.csproj>)
- [OrderPro.Modules.Notification.ContractTests.csproj](<../../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ContractTests/OrderPro.Modules.Notification.ContractTests.csproj>)
- [OrderPro.Modules.Notification.IntegrationTests.csproj](<../../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.IntegrationTests/OrderPro.Modules.Notification.IntegrationTests.csproj>)
- [OrderPro.Modules.Notification.UnitTests.csproj](<../../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.UnitTests/OrderPro.Modules.Notification.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-002](../13-Findings-Register.md#op-arch-002) · علامت‌گذاری پیام شکست‌خورده به عنوان پردازش‌شده

## محدوده بررسی تکمیلی

قاعده تکرار ارسال و ownership feedback. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
