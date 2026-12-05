# ممیزی مدل دامنه

تعداد 530 فایل Domain در اسکن متنی شناسایی شد. در ارزیابی Domain مدل‌های business state، eventها و repository portها از روی declaration فهرست شدند. شباهت ساختاری میان ماژول‌ها به‌تنهایی معیار ادغام نیست.

## کاتالوگ انواع دامنه

| ماژول | فایل Domain | انواع Entity/Root | Domain Event | Enum | کاندید public setter |
|---|---:|---:|---:|---:|---:|
| Assistant | 13 | 2 | 0 | 2 | 0 |
| Catalog | 57 | 8 | 1 | 8 | 0 |
| Customers | 44 | 8 | 2 | 3 | 0 |
| DataImport | 12 | 3 | 0 | 3 | 0 |
| Engagement | 44 | 19 | 0 | 2 | 0 |
| FieldSales | 31 | 12 | 0 | 2 | 0 |
| Finance | 57 | 13 | 2 | 10 | 0 |
| Identity | 46 | 2 | 2 | 8 | 2 |
| Inventory | 37 | 12 | 3 | 4 | 0 |
| MarketingIntel | 40 | 0 | 0 | 12 | 0 |
| Notification | 8 | 1 | 0 | 1 | 0 |
| Ordering | 91 | 23 | 3 | 15 | 0 |
| Pricing | 26 | 6 | 3 | 1 | 0 |
| SalesAi | 24 | 0 | 0 | 10 | 0 |

الگوهای setter برای triage هستند. اثر setter بر invariant و reachability هر مورد اثبات نشده است.

- [RolePermission.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/Roles/RolePermissions/RolePermission.cs>)
- [RuntimeSetting.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/RuntimeSettings/RuntimeSetting.cs>)

در Ordering، بررسی مالکیت سبد پیش از رزرو انجام می‌شود و بازخوانی داخل مسیر commit نیز حضور دارد. این شاهد درباره یک مسیر است. تعریف کامل transitionهای سفارش، کیف پول، stock reservation و دسترسی مشتری نیازمند مرور slice به slice و تصمیم‌های گزارش 12 است. [OP-ARCH-008](13-Findings-Register.md#op-arch-008)
