<div dir="rtl" lang="fa">

# طراحی پایگاه داده

جدول `inventory.Stocks` حفظ شده و ستون `DistributorReservedQuantity` اضافه شده است. فرمول قابل فروش همچنان `MAX(0, OnHandQuantity - ReservedQuantity - QuarantinedQuantity)` است.

جدول `inventory.Warehouses` ستون `IsDistributorManaged` دارد. ایندکس یکتای فیلترشده برای یک انبار فعال مدیریت‌شده در هر شعبه و یک موجودی فعال برای هر زوج انبار و کالا تعریف شده است. مهاجرت پیش از ساخت ایندکس، داده تکراری را با خطا متوقف می‌کند و ردیف را حذف نمی‌کند.

جداول جدید:
- `DistributorOrderTransfers`
- `DistributorOrderReservations`
- `DistributorStockSyncState`
- `DistributorStockSyncBatches`
- `DistributorTransferEvents`
- `DistributorDispatchBatches`
- `DistributorDispatchBatchItems`

کلید خارجی بین ماژول موجودی و سفارش‌گذاری ساخته نشده است.

</div>