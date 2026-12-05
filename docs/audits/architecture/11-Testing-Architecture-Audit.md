# تست و اعمال معماری

Build با SDK 10.0.400 و دستور dotnet build OrderPro.slnx --no-restore --nologo -v:q با کد ۰، صفر خطا و صفر هشدار پایان یافت. اجرای dotnet test OrderPro.slnx --no-build --no-restore -- --filter-not-trait "Category=LocalDb" در دو نوبت ۱۵۲۴ مورد گزارش کرد، ۱۵۱۲ موفق، ۱ ناموفق و ۱۱ skipped. شکست مربوط به Catalog.UnitTests و Public_brands_sql_orders_by_name_then_id_and_keeps_active_only است. مرحله list-tests فقط discovery بود و صفر تست اجرا کرد.

## فهرست 53 پروژه تست

- [OrderPro.Modules.Assistant.ArchitectureTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ArchitectureTests/OrderPro.Modules.Assistant.ArchitectureTests.csproj>)
- [OrderPro.Modules.Assistant.ContractTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ContractTests/OrderPro.Modules.Assistant.ContractTests.csproj>)
- [OrderPro.Modules.Assistant.IntegrationTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.IntegrationTests/OrderPro.Modules.Assistant.IntegrationTests.csproj>)
- [OrderPro.Modules.Assistant.UnitTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/OrderPro.Modules.Assistant.UnitTests.csproj>)
- [OrderPro.Modules.Catalog.ArchitectureTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ArchitectureTests/OrderPro.Modules.Catalog.ArchitectureTests.csproj>)
- [OrderPro.Modules.Catalog.ContractTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ContractTests/OrderPro.Modules.Catalog.ContractTests.csproj>)
- [OrderPro.Modules.Catalog.IntegrationTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.IntegrationTests/OrderPro.Modules.Catalog.IntegrationTests.csproj>)
- [OrderPro.Modules.Catalog.UnitTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/OrderPro.Modules.Catalog.UnitTests.csproj>)
- [OrderPro.Modules.Customers.ArchitectureTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ArchitectureTests/OrderPro.Modules.Customers.ArchitectureTests.csproj>)
- [OrderPro.Modules.Customers.ContractTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ContractTests/OrderPro.Modules.Customers.ContractTests.csproj>)
- [OrderPro.Modules.Customers.IntegrationTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/OrderPro.Modules.Customers.IntegrationTests.csproj>)
- [OrderPro.Modules.Customers.UnitTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.UnitTests/OrderPro.Modules.Customers.UnitTests.csproj>)
- [OrderPro.Modules.Engagement.ArchitectureTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ArchitectureTests/OrderPro.Modules.Engagement.ArchitectureTests.csproj>)
- [OrderPro.Modules.Engagement.ContractTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ContractTests/OrderPro.Modules.Engagement.ContractTests.csproj>)
- [OrderPro.Modules.Engagement.IntegrationTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.IntegrationTests/OrderPro.Modules.Engagement.IntegrationTests.csproj>)
- [OrderPro.Modules.Engagement.UnitTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/OrderPro.Modules.Engagement.UnitTests.csproj>)
- [OrderPro.Modules.FieldSales.ArchitectureTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ArchitectureTests/OrderPro.Modules.FieldSales.ArchitectureTests.csproj>)
- [OrderPro.Modules.FieldSales.ContractTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ContractTests/OrderPro.Modules.FieldSales.ContractTests.csproj>)
- [OrderPro.Modules.FieldSales.IntegrationTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.IntegrationTests/OrderPro.Modules.FieldSales.IntegrationTests.csproj>)
- [OrderPro.Modules.FieldSales.UnitTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.UnitTests/OrderPro.Modules.FieldSales.UnitTests.csproj>)
- [OrderPro.Modules.Finance.ArchitectureTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ArchitectureTests/OrderPro.Modules.Finance.ArchitectureTests.csproj>)
- [OrderPro.Modules.Finance.ContractTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ContractTests/OrderPro.Modules.Finance.ContractTests.csproj>)
- [OrderPro.Modules.Finance.IntegrationTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.IntegrationTests/OrderPro.Modules.Finance.IntegrationTests.csproj>)
- [OrderPro.Modules.Finance.UnitTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.UnitTests/OrderPro.Modules.Finance.UnitTests.csproj>)
- [OrderPro.Modules.Identity.ArchitectureTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ArchitectureTests/OrderPro.Modules.Identity.ArchitectureTests.csproj>)
- [OrderPro.Modules.Identity.ContractTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ContractTests/OrderPro.Modules.Identity.ContractTests.csproj>)
- [OrderPro.Modules.Identity.IntegrationTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.IntegrationTests/OrderPro.Modules.Identity.IntegrationTests.csproj>)
- [OrderPro.Modules.Identity.UnitTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.UnitTests/OrderPro.Modules.Identity.UnitTests.csproj>)
- [OrderPro.Modules.Inventory.ArchitectureTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ArchitectureTests/OrderPro.Modules.Inventory.ArchitectureTests.csproj>)
- [OrderPro.Modules.Inventory.ContractTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ContractTests/OrderPro.Modules.Inventory.ContractTests.csproj>)
- [OrderPro.Modules.Inventory.IntegrationTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.IntegrationTests/OrderPro.Modules.Inventory.IntegrationTests.csproj>)
- [OrderPro.Modules.Inventory.UnitTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/OrderPro.Modules.Inventory.UnitTests.csproj>)
- [OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ArchitectureTests/OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj>)
- [OrderPro.Modules.MarketingIntel.ContractTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ContractTests/OrderPro.Modules.MarketingIntel.ContractTests.csproj>)
- [OrderPro.Modules.MarketingIntel.IntegrationTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.IntegrationTests/OrderPro.Modules.MarketingIntel.IntegrationTests.csproj>)
- [OrderPro.Modules.MarketingIntel.UnitTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.UnitTests/OrderPro.Modules.MarketingIntel.UnitTests.csproj>)
- [OrderPro.Modules.Notification.ArchitectureTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ArchitectureTests/OrderPro.Modules.Notification.ArchitectureTests.csproj>)
- [OrderPro.Modules.Notification.ContractTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ContractTests/OrderPro.Modules.Notification.ContractTests.csproj>)
- [OrderPro.Modules.Notification.IntegrationTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.IntegrationTests/OrderPro.Modules.Notification.IntegrationTests.csproj>)
- [OrderPro.Modules.Notification.UnitTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.UnitTests/OrderPro.Modules.Notification.UnitTests.csproj>)
- [OrderPro.Modules.Ordering.ArchitectureTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ArchitectureTests/OrderPro.Modules.Ordering.ArchitectureTests.csproj>)
- [OrderPro.Modules.Ordering.ContractTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ContractTests/OrderPro.Modules.Ordering.ContractTests.csproj>)
- [OrderPro.Modules.Ordering.IntegrationTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.IntegrationTests/OrderPro.Modules.Ordering.IntegrationTests.csproj>)
- [OrderPro.Modules.Ordering.UnitTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/OrderPro.Modules.Ordering.UnitTests.csproj>)
- [OrderPro.Modules.Pricing.ArchitectureTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ArchitectureTests/OrderPro.Modules.Pricing.ArchitectureTests.csproj>)
- [OrderPro.Modules.Pricing.ContractTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ContractTests/OrderPro.Modules.Pricing.ContractTests.csproj>)
- [OrderPro.Modules.Pricing.IntegrationTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.IntegrationTests/OrderPro.Modules.Pricing.IntegrationTests.csproj>)
- [OrderPro.Modules.Pricing.UnitTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/OrderPro.Modules.Pricing.UnitTests.csproj>)
- [OrderPro.Modules.SalesAi.ArchitectureTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ArchitectureTests/OrderPro.Modules.SalesAi.ArchitectureTests.csproj>)
- [OrderPro.Modules.SalesAi.ContractTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ContractTests/OrderPro.Modules.SalesAi.ContractTests.csproj>)
- [OrderPro.Modules.SalesAi.IntegrationTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.IntegrationTests/OrderPro.Modules.SalesAi.IntegrationTests.csproj>)
- [OrderPro.Modules.SalesAi.UnitTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.UnitTests/OrderPro.Modules.SalesAi.UnitTests.csproj>)
- [OrderPro.ArchitectureTests.csproj](<../../../tests/OrderPro.ArchitectureTests/OrderPro.ArchitectureTests.csproj>)

## قواعد پیشنهادی CI

- مقایسه ProjectReference مستقیم با allowlist per-layer و per-edge، همراه fixture ترکیبی. [OP-ARCH-007](13-Findings-Register.md#op-arch-007)
- جلوگیری از SQL برون‌ماژولی با فهرست schema تحت مالکیت و استثنای مستند، همراه test برای SQL تولیدشده.
- بررسی catalog endpoint و metadata permission برای endpointهای حساس.
- مقایسه EF model با migration history مورد انتظار، سپس تست LocalDB فقط روی fixture ایزوله.
- failure injection برای retry، dead-letter، replay و Checkout serializable commit. معیار موفقیت بر اثر کسب‌وکار بررسی شود.

شکست قرارداد Catalog در [OP-ARCH-010](13-Findings-Register.md#op-arch-010) ثبت شده است. WHERE هنوز IsActive را اعمال می‌کند. خط ۵۶ SQL نام و شناسه را با همان ترتیب مورد انتظار تست مرتب نمی‌کند. [GetBrandsQueryHandler.cs L56](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/Brands/Queries/GetBrands/GetBrandsQueryHandler.cs#L56>)
