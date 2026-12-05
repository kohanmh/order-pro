# ممیزی Ordering

مالکیت قابل مشاهده در محدوده سبد، سفارش، fulfillment، تحویل و مرجوعی است. نقطه نمونه برای بررسی دستی [CheckoutCartCommandHandler.cs](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/Carts/Commands/CheckoutCart/CheckoutCartCommandHandler.cs>) است. جزئیات dependency در ماتریس و محدودیت هر ادعا در گزارش پوشش آمده است.

## ساختار و شواهد

- 9 پروژه و 756 فایل C# در اسکن، شامل 102 فایل handler و 4 پروژه تست مختص ماژول.
- DbContext: [OrderingDbContext.cs](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Database/OrderingDbContext.cs>).
- تعریف Job/Worker: [ProcessInboxJob.cs](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Inbox/ProcessInboxJob.cs>)، [ProcessOutboxJob.cs](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ProcessOutboxJob.cs>)، [ReconcileDiscountReservationsJob.cs](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ReconcileDiscountReservationsJob.cs>).
- مصرف‌کنندگان منتشرشده در graph: یال صریح شناسایی نشد.

## مراجع پروژه

- [OrderPro.Modules.Ordering.Application.csproj](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/OrderPro.Modules.Ordering.Application.csproj>)
- [OrderPro.Modules.Ordering.Domain.csproj](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Domain/OrderPro.Modules.Ordering.Domain.csproj>)
- [OrderPro.Modules.Ordering.Infrastructure.csproj](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/OrderPro.Modules.Ordering.Infrastructure.csproj>)
- [OrderPro.Modules.Ordering.IntegrationEvents.csproj](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.IntegrationEvents/OrderPro.Modules.Ordering.IntegrationEvents.csproj>)
- [OrderPro.Modules.Ordering.Presentation.csproj](<../../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Presentation/OrderPro.Modules.Ordering.Presentation.csproj>)
- [OrderPro.Modules.Ordering.ArchitectureTests.csproj](<../../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ArchitectureTests/OrderPro.Modules.Ordering.ArchitectureTests.csproj>)
- [OrderPro.Modules.Ordering.ContractTests.csproj](<../../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ContractTests/OrderPro.Modules.Ordering.ContractTests.csproj>)
- [OrderPro.Modules.Ordering.IntegrationTests.csproj](<../../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.IntegrationTests/OrderPro.Modules.Ordering.IntegrationTests.csproj>)
- [OrderPro.Modules.Ordering.UnitTests.csproj](<../../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/OrderPro.Modules.Ordering.UnitTests.csproj>)

## یافته‌های مرتبط

- [OP-ARCH-003](../13-Findings-Register.md#op-arch-003) · خواندن جداول مالک ماژول دیگر در FieldSales
- [OP-ARCH-004](../13-Findings-Register.md#op-arch-004) · اختلاف قواعد معماری با قراردادهای PublicApi
- [OP-ARCH-008](../13-Findings-Register.md#op-arch-008) · چند مرحله سازگاری در یک handler طولانی Checkout
- [OP-ARCH-009](../13-Findings-Register.md#op-arch-009) · نوع OrderSagaDbContext بدون مدل یا DbContext

## محدوده بررسی تکمیلی

مرحله Checkout و مالکیت compensation. مرور کامل Entity، CQRS، authorization و تراکنش همه sliceها در این گزارش تکمیل نشده است. به inventory پروژه و نمونه‌های مستند رجوع شود.

[ماتریس مرزها](../03-Module-Boundaries.md) · [امتیاز و شواهد](../15-Module-Scorecard.md) · [پوشش و محدودیت‌ها](../16-Audit-Coverage-and-Limitations.md)
