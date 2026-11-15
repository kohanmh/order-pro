<div dir="rtl" align="right">

# مدرک خطای Race موجودی و Checkout

- محیط: QA محلی؛ شاخهٔ `develop-test`، کامیت `2faa944d`.
- دو Checkout هم‌زمان برای آخرین موجودی: یکی HTTP 200 و Order نهایی `Approved`؛ دیگری HTTP 500.
- SQL Server: خطای `1205`، تراکنش قربانی Deadlock شد.
- استثنا: `SqlException (1205)` → `DbUpdateException` → `InvalidOperationException` → پاسخ HTTP 500.
- محل فراخوانی: `CheckoutCartCommandHandler.Handle` خط ۱۹۹؛ محل مدیریت تراکنش: `OrderingDbContext.ExecuteAsync` خطوط ۱۱۱ تا ۱۴۴.
- `ExecuteAsync` فقط `DbUpdateConcurrencyException`، `DbUpdateException` مستقیم و `SqlException` مستقیم را می‌گیرد. خطای مشاهده‌شده از لایهٔ بالاتر به‌شکل `InvalidOperationException` بسته‌بندی شد.
- موجودی پس از Race: `available=0`؛ فروش بیش از موجودی مشاهده نشد.
- مدرک پاسخ‌ها: [نتیجهٔ بازتولید](inventory-race-repro-20261115093716.json).

در اصلاح، خطای `1205` باید در مرز تراکنش به Retry محدود یا Conflict قابل پیش‌بینی تبدیل شود. Retry باید کل عملیات Checkout و اثرات Idempotency و Reservation را در نظر بگیرد. تست هم‌زمانی باید تضمین کند HTTP 500 برنمی‌گردد و فقط یک سفارش نهایی تأیید می‌شود.

</div>
