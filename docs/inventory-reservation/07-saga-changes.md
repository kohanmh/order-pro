<div dir="rtl" lang="fa">

# تغییر Saga

سفارش با `InventoryReservationMode = DistributorAtomic` پس از `OrderSubmitted` مستقیم به صدور فاکتور می‌رود و `InventoryReservationRequested` منتشر نمی‌کند. سفارش قدیمی مسیر قبلی را حفظ می‌کند.

شکست قطعی صدور فاکتور، یعنی خطای اعتبارسنجی یا مسئله کسب‌وکار، برای سفارش جدید درخواست لغو منتشر می‌کند. خطای گذرا پیام شکست قطعی تولید نمی‌کند و دوباره تلاش می‌شود.

</div>