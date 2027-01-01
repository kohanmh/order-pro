<div dir="rtl" lang="fa">

# جریان رزرو سفارش

وقتی پرچم `Inventory:DistributorAtomicReservationEnabled` روشن باشد، رزرو داخل همان تراکنش ثبت سفارش و پیش از Commit انجام می‌شود. پاسخ موفق `Submitted` است. اگر پرچم خاموش باشد، مسیر قبلی `PendingReservation` حفظ می‌شود.

سبد، پیش‌نمایش و مشاهده کالا رزرو ایجاد نمی‌کنند.

`mermaid
sequenceDiagram
    participant Checkout
    participant Ordering
    participant Inventory
    Checkout->>Ordering: ثبت سفارش
    Ordering->>Ordering: ساخت Order و VendorOrder
    Ordering->>Inventory: usp_ReserveDistributorOrderStock
    Inventory-->>Ordering: رزرو یا کمبود موجودی
    Ordering-->>Checkout: Submitted یا خطای موجودی
`

</div>