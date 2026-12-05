# پوشش و محدودیت ممیزی

شاخه kohan/access-request-state، commit 36521b81ed8990ede907a2ce86cf3a1a3187adae، ۵ دسامبر ۲۰۲۶. در شروع یک تغییر کاری در Catalog.IntegrationTests/StorefrontGlobalOrderingSqlTests.cs وجود داشت. ارزیابی روی working tree انجام شد.

- 5458 فایل tracked در inventory.
- 5140 فایل با پسوندهای cs، csproj، slnx، props، sql و mdc در اسکن محتوایی خوانده شدند. 318 فایل tracked خارج از این اسکن گروهی قرار داشتند. چند فایل Markdown شامل ADR و runbook به صورت هدفمند خوانده شدند و در شمارش گروهی منظور نشده‌اند.
- تعداد فایل‌هایی که تک‌به‌تک تحلیل معنایی شدند ثبت شمارشی نشده است. خواندن برنامه‌ای معادل مرور دستی line-by-line نیست. هیچ ماژول بدون inventory و گزارش موضوعی نمانده است. مرور کامل handlerها، مدل دامنه و تست‌های هر ماژول در این مرحله باز است.
- محدوده، مخزن backend و OrderPro.slnx است. workspace جداگانه Frontend در scope Solution backend ارزیابی نشده است.
- اتصال به محیط production، اجرای migration، broker live، Keycloak live، plans واقعی SQL، داده عملیاتی و بررسی خروجی production انجام نشد. وابستگی NuGet transitive، پیکربندی محیطی، شروط MSBuild runtime و SQL تولیدشده به طور exhaustively بررسی نشده‌اند.

## پوشش هر ماژول

| ماژول | پروژه | C# | handler | تست پروژه | عمق بررسی |
|---|---:|---:|---:|---:|---|
| [Assistant](modules/Assistant.md) | 8 | 188 | 25 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Catalog](modules/Catalog.md) | 9 | 512 | 81 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Customers](modules/Customers.md) | 10 | 472 | 86 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [DataImport](modules/DataImport.md) | 3 | 91 | 6 | 0 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Engagement](modules/Engagement.md) | 9 | 357 | 54 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [FieldSales](modules/FieldSales.md) | 9 | 337 | 57 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Finance](modules/Finance.md) | 9 | 273 | 50 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Identity](modules/Identity.md) | 10 | 383 | 60 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Inventory](modules/Inventory.md) | 10 | 261 | 43 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [MarketingIntel](modules/MarketingIntel.md) | 8 | 589 | 108 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Notification](modules/Notification.md) | 9 | 88 | 6 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Ordering](modules/Ordering.md) | 9 | 756 | 102 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [Pricing](modules/Pricing.md) | 10 | 299 | 47 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |
| [SalesAi](modules/SalesAi.md) | 8 | 285 | 48 | 4 | اسکن و بررسی نمونه، مرور کامل باقی است |

## اجرای اعتبارسنجی

Build با SDK 10.0.400 و دستور dotnet build OrderPro.slnx --no-restore --nologo -v:q با کد ۰، صفر خطا و صفر هشدار پایان یافت. اجرای dotnet test OrderPro.slnx --no-build --no-restore -- --filter-not-trait "Category=LocalDb" در دو نوبت ۱۵۲۴ مورد گزارش کرد، ۱۵۱۲ موفق، ۱ ناموفق و ۱۱ skipped. شکست مربوط به Catalog.UnitTests و Public_brands_sql_orders_by_name_then_id_and_keeps_active_only است. مرحله list-tests فقط discovery بود و صفر تست اجرا کرد.

Category=LocalDb از اجرای کاربردی فیلتر شد. تعداد reported skipped مستقل از شمار موارد خارج‌شده توسط فیلتر است.
