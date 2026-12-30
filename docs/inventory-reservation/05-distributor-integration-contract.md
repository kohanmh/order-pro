<div dir="rtl" lang="fa">

# قرارداد یکپارچه‌سازی شرکت پخش

فرآیند خارجی این رویه‌ها را اجرا می‌کند:
- `inventory.usp_ClaimDistributorOrders`
- `inventory.usp_RecordDistributorDispatchResult`
- `inventory.usp_ApplyDistributorStockSnapshot`

شناسه پایدار سفارش خارجی `VendorOrderId` است. Timeout به معنی رد سفارش نیست. حذف رزرو سفارش پذیرفته‌شده فقط وقتی انجام می‌شود که نتیجه Accepted باشد، اثر سفارش در Snapshot اعلام شده باشد، Sequence برابر Snapshot جاری باشد و `ExternalInvoiceId` مقدار داشته باشد.

</div>