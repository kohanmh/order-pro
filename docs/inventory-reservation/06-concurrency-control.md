<div dir="rtl" lang="fa">

# کنترل هم‌زمانی

رزرو قفل Shared شعبه را با نام `OrderPro:Inventory:Branch:{VendorBranchId}` می‌گیرد و سپس ردیف موجودی را با `UPDLOCK, HOLDLOCK` و ترتیب `StockId` قفل می‌کند. همگام‌سازی همان نام قفل را Exclusive می‌گیرد.

خطای 1205 به `Inventory.ConcurrencyConflict` نگاشت می‌شود. تسویه حداکثر سه تلاش با فاصله ۵۰ و ۱۵۰ میلی‌ثانیه انجام می‌دهد.

</div>