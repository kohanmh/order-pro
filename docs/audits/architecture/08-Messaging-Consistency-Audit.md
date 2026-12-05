# ممیزی پیام‌رسانی و سازگاری

در مسیر مرجع، SaveChanges interceptor رویداد دامنه را به outbox منتقل می‌کند و Quartz آن را dispatch می‌کند. Consumer در ماژول مقصد پیام را وارد Inbox می‌کند. پیکربندی مصرف‌کنندگان در host و هر Module قابل ردیابی است. [InsertOutboxMessagesInterceptor.cs L24](<../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/Outbox/InsertOutboxMessagesInterceptor.cs#L24>) · [Program.cs L69](<../../../src/API/OrderPro.Api/Program.cs#L69>)

- شکست handler در چند job قدیمی terminal می‌شود. [OP-ARCH-002](13-Findings-Register.md#op-arch-002)
- Ordering Outbox مسیر جدا با NextAttemptAtUtc دارد. الگوی مشابه اسمی برای نتیجه موفق/ناموفق کافی نیست. [ProcessOutboxJob.cs L95](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ProcessOutboxJob.cs#L95>)
- شکاف اثر handler و رسید پردازش نشان داده شده است. اثر واقعی تحویل تکراری وابسته به event و idempotency مقصد است. [OP-ARCH-005](13-Findings-Register.md#op-arch-005)
- ترتیب سراسری بین چند queue، retry broker، قابلیت replay و concurrency cluster با اجرای runtime تأیید نشده‌اند. بررسی failure injection باید commit محلی، شکست broker، و دوباره‌تحویل بعد از اثر را پوشش دهد.

## کاتالوگ jobهای پیام

- [ProcessInboxJob.cs](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ReconcileDiscountReservationsJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ReconcileDiscountReservationsJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Outbox/ProcessOutboxJob.cs>)
