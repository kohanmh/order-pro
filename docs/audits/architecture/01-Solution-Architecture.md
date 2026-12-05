# معماری واقعی Solution

مبنای ارزیابی، ADR پذیرفته‌شده و قواعد .cursor است. یک Modular Monolith روی ASP.NET Core 10، با composition در OrderPro.Api، schema و EF context مالک، Dapper برای read و MassTransit/Quartz برای گردش پیام. Host همه 14 ماژول را ثبت می‌کند. DataImport سه پروژه و composition بدون Presentation مجزا دارد.

[docs/adr/0001-adopt-modular-monolith-architecture.md](<../../../docs/adr/0001-adopt-modular-monolith-architecture.md>) · [Program.cs L90](<../../../src/API/OrderPro.Api/Program.cs#L90>)

127 پروژه در مخزن، 127 ورودی Solution و 269 یال ProjectReference استخراج شد. چرخه پروژه 0 مورد. وضعیت ورودی پروژه‌های خارج Solution: src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/OrderPro.Modules.Customers.IntegrationEvents.csproj، src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/OrderPro.Modules.Identity.IntegrationEvents.csproj. یال مستقیم به Domain/Infrastructure خارجی در پروژه‌های تولید ماژول: 0. حذف ProjectReference بر مبنای graph به تنهایی پیشنهاد نشده است.

## نمودار Mermaid پروژه‌ها

نمودار یکپارچه شامل test projectها است. جهت پیکان از مصرف‌کننده به وابستگی است.

~~~mermaid
flowchart LR
  P0["OrderPro.Api"]
  P1["OrderPro.BuildingBlocks.Application"]
  P2["OrderPro.BuildingBlocks.Domain"]
  P3["OrderPro.BuildingBlocks.Infrastructure"]
  P4["OrderPro.BuildingBlocks.Presentation"]
  P5["OrderPro.Modules.Assistant.Application"]
  P6["OrderPro.Modules.Assistant.Domain"]
  P7["OrderPro.Modules.Assistant.Infrastructure"]
  P8["OrderPro.Modules.Assistant.Presentation"]
  P9["OrderPro.Modules.Assistant.ArchitectureTests"]
  P10["OrderPro.Modules.Assistant.ContractTests"]
  P11["OrderPro.Modules.Assistant.IntegrationTests"]
  P12["OrderPro.Modules.Assistant.UnitTests"]
  P13["OrderPro.Modules.Catalog.Application"]
  P14["OrderPro.Modules.Catalog.Domain"]
  P15["OrderPro.Modules.Catalog.Infrastructure"]
  P16["OrderPro.Modules.Catalog.Presentation"]
  P17["OrderPro.Modules.Catalog.PublicApi"]
  P18["OrderPro.Modules.Catalog.ArchitectureTests"]
  P19["OrderPro.Modules.Catalog.ContractTests"]
  P20["OrderPro.Modules.Catalog.IntegrationTests"]
  P21["OrderPro.Modules.Catalog.UnitTests"]
  P22["OrderPro.Modules.Customers.Application"]
  P23["OrderPro.Modules.Customers.Domain"]
  P24["OrderPro.Modules.Customers.Infrastructure"]
  P25["OrderPro.Modules.Customers.IntegrationEvents"]
  P26["OrderPro.Modules.Customers.Presentation"]
  P27["OrderPro.Modules.Customers.PublicApi"]
  P28["OrderPro.Modules.Customers.ArchitectureTests"]
  P29["OrderPro.Modules.Customers.ContractTests"]
  P30["OrderPro.Modules.Customers.IntegrationTests"]
  P31["OrderPro.Modules.Customers.UnitTests"]
  P32["OrderPro.Modules.DataImport.Application"]
  P33["OrderPro.Modules.DataImport.Domain"]
  P34["OrderPro.Modules.DataImport.Infrastructure"]
  P35["OrderPro.Modules.Engagement.Application"]
  P36["OrderPro.Modules.Engagement.Domain"]
  P37["OrderPro.Modules.Engagement.Infrastructure"]
  P38["OrderPro.Modules.Engagement.Presentation"]
  P39["OrderPro.Modules.Engagement.PublicApi"]
  P40["OrderPro.Modules.Engagement.ArchitectureTests"]
  P41["OrderPro.Modules.Engagement.ContractTests"]
  P42["OrderPro.Modules.Engagement.IntegrationTests"]
  P43["OrderPro.Modules.Engagement.UnitTests"]
  P44["OrderPro.Modules.FieldSales.Application"]
  P45["OrderPro.Modules.FieldSales.Domain"]
  P46["OrderPro.Modules.FieldSales.Infrastructure"]
  P47["OrderPro.Modules.FieldSales.Presentation"]
  P48["OrderPro.Modules.FieldSales.PublicApi"]
  P49["OrderPro.Modules.FieldSales.ArchitectureTests"]
  P50["OrderPro.Modules.FieldSales.ContractTests"]
  P51["OrderPro.Modules.FieldSales.IntegrationTests"]
  P52["OrderPro.Modules.FieldSales.UnitTests"]
  P53["OrderPro.Modules.Finance.Application"]
  P54["OrderPro.Modules.Finance.Domain"]
  P55["OrderPro.Modules.Finance.Infrastructure"]
  P56["OrderPro.Modules.Finance.IntegrationEvents"]
  P57["OrderPro.Modules.Finance.Presentation"]
  P58["OrderPro.Modules.Finance.ArchitectureTests"]
  P59["OrderPro.Modules.Finance.ContractTests"]
  P60["OrderPro.Modules.Finance.IntegrationTests"]
  P61["OrderPro.Modules.Finance.UnitTests"]
  P62["OrderPro.Modules.Identity.Application"]
  P63["OrderPro.Modules.Identity.Domain"]
  P64["OrderPro.Modules.Identity.Infrastructure"]
  P65["OrderPro.Modules.Identity.IntegrationEvents"]
  P66["OrderPro.Modules.Identity.Presentation"]
  P67["OrderPro.Modules.Identity.PublicApi"]
  P68["OrderPro.Modules.Identity.ArchitectureTests"]
  P69["OrderPro.Modules.Identity.ContractTests"]
  P70["OrderPro.Modules.Identity.IntegrationTests"]
  P71["OrderPro.Modules.Identity.UnitTests"]
  P72["OrderPro.Modules.Inventory.Application"]
  P73["OrderPro.Modules.Inventory.Domain"]
  P74["OrderPro.Modules.Inventory.Infrastructure"]
  P75["OrderPro.Modules.Inventory.IntegrationEvents"]
  P76["OrderPro.Modules.Inventory.Presentation"]
  P77["OrderPro.Modules.Inventory.PublicApi"]
  P78["OrderPro.Modules.Inventory.ArchitectureTests"]
  P79["OrderPro.Modules.Inventory.ContractTests"]
  P80["OrderPro.Modules.Inventory.IntegrationTests"]
  P81["OrderPro.Modules.Inventory.UnitTests"]
  P82["OrderPro.Modules.MarketingIntel.Application"]
  P83["OrderPro.Modules.MarketingIntel.Domain"]
  P84["OrderPro.Modules.MarketingIntel.Infrastructure"]
  P85["OrderPro.Modules.MarketingIntel.Presentation"]
  P86["OrderPro.Modules.MarketingIntel.ArchitectureTests"]
  P87["OrderPro.Modules.MarketingIntel.ContractTests"]
  P88["OrderPro.Modules.MarketingIntel.IntegrationTests"]
  P89["OrderPro.Modules.MarketingIntel.UnitTests"]
  P90["OrderPro.Modules.Notification.Application"]
  P91["OrderPro.Modules.Notification.Domain"]
  P92["OrderPro.Modules.Notification.Infrastructure"]
  P93["OrderPro.Modules.Notification.IntegrationEvents"]
  P94["OrderPro.Modules.Notification.Presentation"]
  P95["OrderPro.Modules.Notification.ArchitectureTests"]
  P96["OrderPro.Modules.Notification.ContractTests"]
  P97["OrderPro.Modules.Notification.IntegrationTests"]
  P98["OrderPro.Modules.Notification.UnitTests"]
  P99["OrderPro.Modules.Ordering.Application"]
  P100["OrderPro.Modules.Ordering.Domain"]
  P101["OrderPro.Modules.Ordering.Infrastructure"]
  P102["OrderPro.Modules.Ordering.IntegrationEvents"]
  P103["OrderPro.Modules.Ordering.Presentation"]
  P104["OrderPro.Modules.Ordering.ArchitectureTests"]
  P105["OrderPro.Modules.Ordering.ContractTests"]
  P106["OrderPro.Modules.Ordering.IntegrationTests"]
  P107["OrderPro.Modules.Ordering.UnitTests"]
  P108["OrderPro.Modules.Pricing.Application"]
  P109["OrderPro.Modules.Pricing.Domain"]
  P110["OrderPro.Modules.Pricing.Infrastructure"]
  P111["OrderPro.Modules.Pricing.IntegrationEvents"]
  P112["OrderPro.Modules.Pricing.Presentation"]
  P113["OrderPro.Modules.Pricing.PublicApi"]
  P114["OrderPro.Modules.Pricing.ArchitectureTests"]
  P115["OrderPro.Modules.Pricing.ContractTests"]
  P116["OrderPro.Modules.Pricing.IntegrationTests"]
  P117["OrderPro.Modules.Pricing.UnitTests"]
  P118["OrderPro.Modules.SalesAi.Application"]
  P119["OrderPro.Modules.SalesAi.Domain"]
  P120["OrderPro.Modules.SalesAi.Infrastructure"]
  P121["OrderPro.Modules.SalesAi.Presentation"]
  P122["OrderPro.Modules.SalesAi.ArchitectureTests"]
  P123["OrderPro.Modules.SalesAi.ContractTests"]
  P124["OrderPro.Modules.SalesAi.IntegrationTests"]
  P125["OrderPro.Modules.SalesAi.UnitTests"]
  P126["OrderPro.ArchitectureTests"]
  P0 --> P24
  P0 --> P15
  P0 --> P64
  P0 --> P101
  P0 --> P110
  P0 --> P74
  P0 --> P55
  P0 --> P46
  P0 --> P37
  P0 --> P92
  P0 --> P84
  P0 --> P7
  P0 --> P120
  P0 --> P34
  P1 --> P2
  P3 --> P1
  P4 --> P2
  P5 --> P6
  P5 --> P1
  P6 --> P2
  P7 --> P5
  P7 --> P8
  P7 --> P3
  P8 --> P5
  P8 --> P4
  P8 --> P3
  P9 --> P5
  P9 --> P8
  P9 --> P7
  P10 --> P5
  P10 --> P8
  P11 --> P7
  P12 --> P6
  P12 --> P7
  P13 --> P14
  P13 --> P1
  P13 --> P113
  P13 --> P27
  P13 --> P39
  P13 --> P77
  P13 --> P67
  P14 --> P2
  P15 --> P13
  P15 --> P16
  P15 --> P17
  P15 --> P3
  P16 --> P13
  P16 --> P4
  P16 --> P111
  P16 --> P113
  P16 --> P48
  P17 --> P2
  P18 --> P15
  P19 --> P13
  P19 --> P16
  P20 --> P15
  P21 --> P14
  P21 --> P13
  P21 --> P4
  P22 --> P113
  P22 --> P23
  P22 --> P1
  P23 --> P2
  P24 --> P22
  P24 --> P26
  P24 --> P27
  P24 --> P3
  P26 --> P22
  P26 --> P4
  P26 --> P65
  P28 --> P24
  P29 --> P22
  P29 --> P26
  P30 --> P24
  P31 --> P22
  P31 --> P23
  P32 --> P33
  P32 --> P1
  P33 --> P2
  P34 --> P32
  P34 --> P17
  P34 --> P27
  P34 --> P113
  P34 --> P3
  P35 --> P36
  P35 --> P27
  P35 --> P113
  P35 --> P1
  P36 --> P2
  P37 --> P35
  P37 --> P38
  P37 --> P39
  P37 --> P3
  P38 --> P35
  P38 --> P4
  P40 --> P37
  P41 --> P35
  P41 --> P38
  P42 --> P37
  P43 --> P35
  P43 --> P36
  P44 --> P45
  P44 --> P1
  P45 --> P2
  P46 --> P44
  P46 --> P47
  P46 --> P48
  P46 --> P3
  P47 --> P44
  P47 --> P4
  P49 --> P46
  P50 --> P44
  P50 --> P47
  P51 --> P46
  P52 --> P44
  P52 --> P45
  P53 --> P54
  P53 --> P56
  P53 --> P1
  P54 --> P2
  P55 --> P53
  P55 --> P57
  P55 --> P3
  P56 --> P1
  P57 --> P53
  P57 --> P56
  P57 --> P4
  P58 --> P55
  P59 --> P53
  P59 --> P57
  P60 --> P55
  P61 --> P53
  P61 --> P54
  P62 --> P63
  P62 --> P65
  P62 --> P1
  P63 --> P2
  P64 --> P62
  P64 --> P66
  P64 --> P67
  P64 --> P3
  P65 --> P1
  P66 --> P62
  P66 --> P4
  P66 --> P3
  P68 --> P64
  P69 --> P62
  P69 --> P66
  P70 --> P64
  P71 --> P63
  P71 --> P62
  P72 --> P73
  P72 --> P75
  P72 --> P1
  P72 --> P27
  P73 --> P2
  P74 --> P72
  P74 --> P76
  P74 --> P77
  P74 --> P3
  P75 --> P1
  P76 --> P72
  P76 --> P75
  P76 --> P4
  P77 --> P2
  P78 --> P74
  P79 --> P72
  P79 --> P76
  P80 --> P74
  P81 --> P72
  P81 --> P73
  P82 --> P83
  P82 --> P1
  P83 --> P2
  P84 --> P82
  P84 --> P85
  P84 --> P3
  P85 --> P82
  P85 --> P4
  P85 --> P3
  P86 --> P82
  P86 --> P85
  P86 --> P84
  P87 --> P82
  P87 --> P85
  P88 --> P84
  P89 --> P82
  P89 --> P83
  P90 --> P91
  P90 --> P1
  P91 --> P2
  P92 --> P90
  P92 --> P94
  P92 --> P3
  P93 --> P1
  P94 --> P90
  P94 --> P93
  P94 --> P4
  P95 --> P92
  P96 --> P90
  P96 --> P94
  P97 --> P92
  P98 --> P90
  P98 --> P91
  P98 --> P92
  P98 --> P2
  P99 --> P100
  P99 --> P102
  P99 --> P1
  P99 --> P113
  P99 --> P27
  P99 --> P17
  P99 --> P77
  P99 --> P39
  P100 --> P2
  P101 --> P99
  P101 --> P103
  P101 --> P3
  P102 --> P1
  P103 --> P99
  P103 --> P75
  P103 --> P56
  P103 --> P93
  P103 --> P4
  P104 --> P101
  P105 --> P99
  P105 --> P103
  P106 --> P101
  P107 --> P99
  P107 --> P100
  P108 --> P109
  P108 --> P111
  P108 --> P1
  P108 --> P17
  P108 --> P27
  P109 --> P2
  P110 --> P108
  P110 --> P112
  P110 --> P113
  P110 --> P3
  P111 --> P1
  P112 --> P108
  P112 --> P4
  P113 --> P2
  P114 --> P110
  P115 --> P108
  P115 --> P112
  P116 --> P110
  P117 --> P109
  P118 --> P119
  P118 --> P1
  P119 --> P2
  P120 --> P118
  P120 --> P121
  P120 --> P3
  P121 --> P118
  P121 --> P4
  P121 --> P3
  P122 --> P118
  P122 --> P121
  P122 --> P120
  P123 --> P118
  P123 --> P121
  P124 --> P120
  P125 --> P119
  P125 --> P118
  P125 --> P120
  P126 --> P0
~~~

## فهرست پروژه و NuGet مستقیم

| پروژه | ProjectReference | PackageReference |
|---|---|---|
| [OrderPro.Api.csproj](<../../../src/API/OrderPro.Api/OrderPro.Api.csproj>) | OrderPro.Modules.Customers.Infrastructure، OrderPro.Modules.Catalog.Infrastructure، OrderPro.Modules.Identity.Infrastructure، OrderPro.Modules.Ordering.Infrastructure، OrderPro.Modules.Pricing.Infrastructure، OrderPro.Modules.Inventory.Infrastructure، OrderPro.Modules.Finance.Infrastructure، OrderPro.Modules.FieldSales.Infrastructure، OrderPro.Modules.Engagement.Infrastructure، OrderPro.Modules.Notification.Infrastructure، OrderPro.Modules.MarketingIntel.Infrastructure، OrderPro.Modules.Assistant.Infrastructure، OrderPro.Modules.SalesAi.Infrastructure، OrderPro.Modules.DataImport.Infrastructure | Microsoft.AspNetCore.OpenApi، AspNetCore.HealthChecks.UI.Client، Microsoft.EntityFrameworkCore.Tools، Serilog.AspNetCore، Serilog.Sinks.Seq، Swashbuckle.AspNetCore |
| [OrderPro.BuildingBlocks.Application.csproj](<../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Application/OrderPro.BuildingBlocks.Application.csproj>) | OrderPro.BuildingBlocks.Domain | Dapper، FluentValidation.DependencyInjectionExtensions، MediatR، Microsoft.Extensions.Logging.Abstractions، Serilog |
| [OrderPro.BuildingBlocks.Domain.csproj](<../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Domain/OrderPro.BuildingBlocks.Domain.csproj>) | — | MediatR.Contracts |
| [OrderPro.BuildingBlocks.Infrastructure.csproj](<../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/OrderPro.BuildingBlocks.Infrastructure.csproj>) | OrderPro.BuildingBlocks.Application | AspNetCore.HealthChecks.Rabbitmq، AspNetCore.HealthChecks.Redis، AspNetCore.HealthChecks.SqlServer، AspNetCore.HealthChecks.Uris، MassTransit، MassTransit.RabbitMQ، MassTransit.Redis، Microsoft.AspNetCore.Authentication.JwtBearer، Microsoft.EntityFrameworkCore.SqlServer، Microsoft.Extensions.Caching.StackExchangeRedis، Newtonsoft.Json، Quartz.Extensions.Hosting، Scrutor |
| [OrderPro.BuildingBlocks.Presentation.csproj](<../../../src/BuildingBlocks/OrderPro.BuildingBlocks.Presentation/OrderPro.BuildingBlocks.Presentation.csproj>) | OrderPro.BuildingBlocks.Domain | Asp.Versioning.Http، Asp.Versioning.Mvc.ApiExplorer، DocumentFormat.OpenXml، MassTransit.Abstractions |
| [OrderPro.Modules.Assistant.Application.csproj](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/OrderPro.Modules.Assistant.Application.csproj>) | OrderPro.Modules.Assistant.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Assistant.Domain.csproj](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Domain/OrderPro.Modules.Assistant.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Assistant.Infrastructure.csproj](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/OrderPro.Modules.Assistant.Infrastructure.csproj>) | OrderPro.Modules.Assistant.Application، OrderPro.Modules.Assistant.Presentation، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http.Resilience |
| [OrderPro.Modules.Assistant.Presentation.csproj](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/OrderPro.Modules.Assistant.Presentation.csproj>) | OrderPro.Modules.Assistant.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Assistant.ArchitectureTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ArchitectureTests/OrderPro.Modules.Assistant.ArchitectureTests.csproj>) | OrderPro.Modules.Assistant.Application، OrderPro.Modules.Assistant.Presentation، OrderPro.Modules.Assistant.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Assistant.ContractTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.ContractTests/OrderPro.Modules.Assistant.ContractTests.csproj>) | OrderPro.Modules.Assistant.Application، OrderPro.Modules.Assistant.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Assistant.IntegrationTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.IntegrationTests/OrderPro.Modules.Assistant.IntegrationTests.csproj>) | OrderPro.Modules.Assistant.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Assistant.UnitTests.csproj](<../../../src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/OrderPro.Modules.Assistant.UnitTests.csproj>) | OrderPro.Modules.Assistant.Domain، OrderPro.Modules.Assistant.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Catalog.Application.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/OrderPro.Modules.Catalog.Application.csproj>) | OrderPro.Modules.Catalog.Domain، OrderPro.BuildingBlocks.Application، OrderPro.Modules.Pricing.PublicApi، OrderPro.Modules.Customers.PublicApi، OrderPro.Modules.Engagement.PublicApi، OrderPro.Modules.Inventory.PublicApi، OrderPro.Modules.Identity.PublicApi | — |
| [OrderPro.Modules.Catalog.Domain.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Domain/OrderPro.Modules.Catalog.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Catalog.Infrastructure.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/OrderPro.Modules.Catalog.Infrastructure.csproj>) | OrderPro.Modules.Catalog.Application، OrderPro.Modules.Catalog.Presentation، OrderPro.Modules.Catalog.PublicApi، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http |
| [OrderPro.Modules.Catalog.Presentation.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Presentation/OrderPro.Modules.Catalog.Presentation.csproj>) | OrderPro.Modules.Catalog.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.Modules.Pricing.IntegrationEvents، OrderPro.Modules.Pricing.PublicApi، OrderPro.Modules.FieldSales.PublicApi | — |
| [OrderPro.Modules.Catalog.PublicApi.csproj](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.PublicApi/OrderPro.Modules.Catalog.PublicApi.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Catalog.ArchitectureTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ArchitectureTests/OrderPro.Modules.Catalog.ArchitectureTests.csproj>) | OrderPro.Modules.Catalog.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Catalog.ContractTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.ContractTests/OrderPro.Modules.Catalog.ContractTests.csproj>) | OrderPro.Modules.Catalog.Application، OrderPro.Modules.Catalog.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Catalog.IntegrationTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.IntegrationTests/OrderPro.Modules.Catalog.IntegrationTests.csproj>) | OrderPro.Modules.Catalog.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Catalog.UnitTests.csproj](<../../../src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/OrderPro.Modules.Catalog.UnitTests.csproj>) | OrderPro.Modules.Catalog.Domain، OrderPro.Modules.Catalog.Application، OrderPro.BuildingBlocks.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Customers.Application.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Application/OrderPro.Modules.Customers.Application.csproj>) | OrderPro.Modules.Pricing.PublicApi، OrderPro.Modules.Customers.Domain، OrderPro.Modules.Customers.IntegrationEvents، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Customers.Domain.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/OrderPro.Modules.Customers.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Customers.Infrastructure.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj>) | OrderPro.Modules.Customers.Application، OrderPro.Modules.Customers.Presentation، OrderPro.Modules.Customers.PublicApi، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http.Resilience |
| [OrderPro.Modules.Customers.IntegrationEvents.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/OrderPro.Modules.Customers.IntegrationEvents.csproj>) | — | — |
| [OrderPro.Modules.Customers.Presentation.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/OrderPro.Modules.Customers.Presentation.csproj>) | OrderPro.Modules.Customers.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.Modules.Identity.IntegrationEvents | — |
| [OrderPro.Modules.Customers.PublicApi.csproj](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.PublicApi/OrderPro.Modules.Customers.PublicApi.csproj>) | — | — |
| [OrderPro.Modules.Customers.ArchitectureTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ArchitectureTests/OrderPro.Modules.Customers.ArchitectureTests.csproj>) | OrderPro.Modules.Customers.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Customers.ContractTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.ContractTests/OrderPro.Modules.Customers.ContractTests.csproj>) | OrderPro.Modules.Customers.Application، OrderPro.Modules.Customers.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Customers.IntegrationTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.IntegrationTests/OrderPro.Modules.Customers.IntegrationTests.csproj>) | OrderPro.Modules.Customers.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Customers.UnitTests.csproj](<../../../src/Modules/Customers/tests/OrderPro.Modules.Customers.UnitTests/OrderPro.Modules.Customers.UnitTests.csproj>) | OrderPro.Modules.Customers.Application، OrderPro.Modules.Customers.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.DataImport.Application.csproj](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Application/OrderPro.Modules.DataImport.Application.csproj>) | OrderPro.Modules.DataImport.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.DataImport.Domain.csproj](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Domain/OrderPro.Modules.DataImport.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.DataImport.Infrastructure.csproj](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/OrderPro.Modules.DataImport.Infrastructure.csproj>) | OrderPro.Modules.DataImport.Application، OrderPro.Modules.Catalog.PublicApi، OrderPro.Modules.Customers.PublicApi، OrderPro.Modules.Pricing.PublicApi، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Engagement.Application.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Application/OrderPro.Modules.Engagement.Application.csproj>) | OrderPro.Modules.Engagement.Domain، OrderPro.Modules.Customers.PublicApi، OrderPro.Modules.Pricing.PublicApi، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Engagement.Domain.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Domain/OrderPro.Modules.Engagement.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Engagement.Infrastructure.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/OrderPro.Modules.Engagement.Infrastructure.csproj>) | OrderPro.Modules.Engagement.Application، OrderPro.Modules.Engagement.Presentation، OrderPro.Modules.Engagement.PublicApi، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Engagement.Presentation.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/OrderPro.Modules.Engagement.Presentation.csproj>) | OrderPro.Modules.Engagement.Application، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.Engagement.PublicApi.csproj](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.PublicApi/OrderPro.Modules.Engagement.PublicApi.csproj>) | — | — |
| [OrderPro.Modules.Engagement.ArchitectureTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ArchitectureTests/OrderPro.Modules.Engagement.ArchitectureTests.csproj>) | OrderPro.Modules.Engagement.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Engagement.ContractTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.ContractTests/OrderPro.Modules.Engagement.ContractTests.csproj>) | OrderPro.Modules.Engagement.Application، OrderPro.Modules.Engagement.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Engagement.IntegrationTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.IntegrationTests/OrderPro.Modules.Engagement.IntegrationTests.csproj>) | OrderPro.Modules.Engagement.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Engagement.UnitTests.csproj](<../../../src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/OrderPro.Modules.Engagement.UnitTests.csproj>) | OrderPro.Modules.Engagement.Application، OrderPro.Modules.Engagement.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.FieldSales.Application.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/OrderPro.Modules.FieldSales.Application.csproj>) | OrderPro.Modules.FieldSales.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.FieldSales.Domain.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Domain/OrderPro.Modules.FieldSales.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.FieldSales.Infrastructure.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/OrderPro.Modules.FieldSales.Infrastructure.csproj>) | OrderPro.Modules.FieldSales.Application، OrderPro.Modules.FieldSales.Presentation، OrderPro.Modules.FieldSales.PublicApi، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.FieldSales.Presentation.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Presentation/OrderPro.Modules.FieldSales.Presentation.csproj>) | OrderPro.Modules.FieldSales.Application، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.FieldSales.PublicApi.csproj](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.PublicApi/OrderPro.Modules.FieldSales.PublicApi.csproj>) | — | — |
| [OrderPro.Modules.FieldSales.ArchitectureTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ArchitectureTests/OrderPro.Modules.FieldSales.ArchitectureTests.csproj>) | OrderPro.Modules.FieldSales.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.FieldSales.ContractTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.ContractTests/OrderPro.Modules.FieldSales.ContractTests.csproj>) | OrderPro.Modules.FieldSales.Application، OrderPro.Modules.FieldSales.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.FieldSales.IntegrationTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.IntegrationTests/OrderPro.Modules.FieldSales.IntegrationTests.csproj>) | OrderPro.Modules.FieldSales.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.FieldSales.UnitTests.csproj](<../../../src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.UnitTests/OrderPro.Modules.FieldSales.UnitTests.csproj>) | OrderPro.Modules.FieldSales.Application، OrderPro.Modules.FieldSales.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Finance.Application.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Application/OrderPro.Modules.Finance.Application.csproj>) | OrderPro.Modules.Finance.Domain، OrderPro.Modules.Finance.IntegrationEvents، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Finance.Domain.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Domain/OrderPro.Modules.Finance.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Finance.Infrastructure.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/OrderPro.Modules.Finance.Infrastructure.csproj>) | OrderPro.Modules.Finance.Application، OrderPro.Modules.Finance.Presentation، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Finance.IntegrationEvents.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.IntegrationEvents/OrderPro.Modules.Finance.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Finance.Presentation.csproj](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Presentation/OrderPro.Modules.Finance.Presentation.csproj>) | OrderPro.Modules.Finance.Application، OrderPro.Modules.Finance.IntegrationEvents، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.Finance.ArchitectureTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ArchitectureTests/OrderPro.Modules.Finance.ArchitectureTests.csproj>) | OrderPro.Modules.Finance.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Finance.ContractTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.ContractTests/OrderPro.Modules.Finance.ContractTests.csproj>) | OrderPro.Modules.Finance.Application، OrderPro.Modules.Finance.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Finance.IntegrationTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.IntegrationTests/OrderPro.Modules.Finance.IntegrationTests.csproj>) | OrderPro.Modules.Finance.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Finance.UnitTests.csproj](<../../../src/Modules/Finance/tests/OrderPro.Modules.Finance.UnitTests/OrderPro.Modules.Finance.UnitTests.csproj>) | OrderPro.Modules.Finance.Application، OrderPro.Modules.Finance.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Identity.Application.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Application/OrderPro.Modules.Identity.Application.csproj>) | OrderPro.Modules.Identity.Domain، OrderPro.Modules.Identity.IntegrationEvents، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Identity.Domain.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/OrderPro.Modules.Identity.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Identity.Infrastructure.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/OrderPro.Modules.Identity.Infrastructure.csproj>) | OrderPro.Modules.Identity.Application، OrderPro.Modules.Identity.Presentation، OrderPro.Modules.Identity.PublicApi، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Identity.IntegrationEvents.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/OrderPro.Modules.Identity.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Identity.Presentation.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/OrderPro.Modules.Identity.Presentation.csproj>) | OrderPro.Modules.Identity.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.Identity.PublicApi.csproj](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.PublicApi/OrderPro.Modules.Identity.PublicApi.csproj>) | — | — |
| [OrderPro.Modules.Identity.ArchitectureTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ArchitectureTests/OrderPro.Modules.Identity.ArchitectureTests.csproj>) | OrderPro.Modules.Identity.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Identity.ContractTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.ContractTests/OrderPro.Modules.Identity.ContractTests.csproj>) | OrderPro.Modules.Identity.Application، OrderPro.Modules.Identity.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Identity.IntegrationTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.IntegrationTests/OrderPro.Modules.Identity.IntegrationTests.csproj>) | OrderPro.Modules.Identity.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Identity.UnitTests.csproj](<../../../src/Modules/Identity/tests/OrderPro.Modules.Identity.UnitTests/OrderPro.Modules.Identity.UnitTests.csproj>) | OrderPro.Modules.Identity.Domain، OrderPro.Modules.Identity.Application | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Inventory.Application.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Application/OrderPro.Modules.Inventory.Application.csproj>) | OrderPro.Modules.Inventory.Domain، OrderPro.Modules.Inventory.IntegrationEvents، OrderPro.BuildingBlocks.Application، OrderPro.Modules.Customers.PublicApi | — |
| [OrderPro.Modules.Inventory.Domain.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Domain/OrderPro.Modules.Inventory.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Inventory.Infrastructure.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/OrderPro.Modules.Inventory.Infrastructure.csproj>) | OrderPro.Modules.Inventory.Application، OrderPro.Modules.Inventory.Presentation، OrderPro.Modules.Inventory.PublicApi، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http |
| [OrderPro.Modules.Inventory.IntegrationEvents.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.IntegrationEvents/OrderPro.Modules.Inventory.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Inventory.Presentation.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Presentation/OrderPro.Modules.Inventory.Presentation.csproj>) | OrderPro.Modules.Inventory.Application، OrderPro.Modules.Inventory.IntegrationEvents، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.Inventory.PublicApi.csproj](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.PublicApi/OrderPro.Modules.Inventory.PublicApi.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Inventory.ArchitectureTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ArchitectureTests/OrderPro.Modules.Inventory.ArchitectureTests.csproj>) | OrderPro.Modules.Inventory.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Inventory.ContractTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.ContractTests/OrderPro.Modules.Inventory.ContractTests.csproj>) | OrderPro.Modules.Inventory.Application، OrderPro.Modules.Inventory.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Inventory.IntegrationTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.IntegrationTests/OrderPro.Modules.Inventory.IntegrationTests.csproj>) | OrderPro.Modules.Inventory.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Inventory.UnitTests.csproj](<../../../src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/OrderPro.Modules.Inventory.UnitTests.csproj>) | OrderPro.Modules.Inventory.Application، OrderPro.Modules.Inventory.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.MarketingIntel.Application.csproj](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Application/OrderPro.Modules.MarketingIntel.Application.csproj>) | OrderPro.Modules.MarketingIntel.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.MarketingIntel.Domain.csproj](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Domain/OrderPro.Modules.MarketingIntel.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.MarketingIntel.Infrastructure.csproj](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/OrderPro.Modules.MarketingIntel.Infrastructure.csproj>) | OrderPro.Modules.MarketingIntel.Application، OrderPro.Modules.MarketingIntel.Presentation، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http |
| [OrderPro.Modules.MarketingIntel.Presentation.csproj](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/OrderPro.Modules.MarketingIntel.Presentation.csproj>) | OrderPro.Modules.MarketingIntel.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ArchitectureTests/OrderPro.Modules.MarketingIntel.ArchitectureTests.csproj>) | OrderPro.Modules.MarketingIntel.Application، OrderPro.Modules.MarketingIntel.Presentation، OrderPro.Modules.MarketingIntel.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.MarketingIntel.ContractTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.ContractTests/OrderPro.Modules.MarketingIntel.ContractTests.csproj>) | OrderPro.Modules.MarketingIntel.Application، OrderPro.Modules.MarketingIntel.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.MarketingIntel.IntegrationTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.IntegrationTests/OrderPro.Modules.MarketingIntel.IntegrationTests.csproj>) | OrderPro.Modules.MarketingIntel.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.MarketingIntel.UnitTests.csproj](<../../../src/Modules/MarketingIntel/tests/OrderPro.Modules.MarketingIntel.UnitTests/OrderPro.Modules.MarketingIntel.UnitTests.csproj>) | OrderPro.Modules.MarketingIntel.Application، OrderPro.Modules.MarketingIntel.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Notification.Application.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Application/OrderPro.Modules.Notification.Application.csproj>) | OrderPro.Modules.Notification.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Notification.Domain.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Domain/OrderPro.Modules.Notification.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Notification.Infrastructure.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/OrderPro.Modules.Notification.Infrastructure.csproj>) | OrderPro.Modules.Notification.Application، OrderPro.Modules.Notification.Presentation، OrderPro.BuildingBlocks.Infrastructure | Lib.Net.Http.WebPush |
| [OrderPro.Modules.Notification.IntegrationEvents.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.IntegrationEvents/OrderPro.Modules.Notification.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Notification.Presentation.csproj](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/OrderPro.Modules.Notification.Presentation.csproj>) | OrderPro.Modules.Notification.Application، OrderPro.Modules.Notification.IntegrationEvents، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.Notification.ArchitectureTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ArchitectureTests/OrderPro.Modules.Notification.ArchitectureTests.csproj>) | OrderPro.Modules.Notification.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Notification.ContractTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.ContractTests/OrderPro.Modules.Notification.ContractTests.csproj>) | OrderPro.Modules.Notification.Application، OrderPro.Modules.Notification.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Notification.IntegrationTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.IntegrationTests/OrderPro.Modules.Notification.IntegrationTests.csproj>) | OrderPro.Modules.Notification.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Notification.UnitTests.csproj](<../../../src/Modules/Notification/tests/OrderPro.Modules.Notification.UnitTests/OrderPro.Modules.Notification.UnitTests.csproj>) | OrderPro.Modules.Notification.Application، OrderPro.Modules.Notification.Domain، OrderPro.Modules.Notification.Infrastructure، OrderPro.BuildingBlocks.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Ordering.Application.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/OrderPro.Modules.Ordering.Application.csproj>) | OrderPro.Modules.Ordering.Domain، OrderPro.Modules.Ordering.IntegrationEvents، OrderPro.BuildingBlocks.Application، OrderPro.Modules.Pricing.PublicApi، OrderPro.Modules.Customers.PublicApi، OrderPro.Modules.Catalog.PublicApi، OrderPro.Modules.Inventory.PublicApi، OrderPro.Modules.Engagement.PublicApi | — |
| [OrderPro.Modules.Ordering.Domain.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Domain/OrderPro.Modules.Ordering.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Ordering.Infrastructure.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/OrderPro.Modules.Ordering.Infrastructure.csproj>) | OrderPro.Modules.Ordering.Application، OrderPro.Modules.Ordering.Presentation، OrderPro.BuildingBlocks.Infrastructure | MassTransit.EntityFrameworkCore، Microsoft.Extensions.Http |
| [OrderPro.Modules.Ordering.IntegrationEvents.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.IntegrationEvents/OrderPro.Modules.Ordering.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Ordering.Presentation.csproj](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Presentation/OrderPro.Modules.Ordering.Presentation.csproj>) | OrderPro.Modules.Ordering.Application، OrderPro.Modules.Inventory.IntegrationEvents، OrderPro.Modules.Finance.IntegrationEvents، OrderPro.Modules.Notification.IntegrationEvents، OrderPro.BuildingBlocks.Presentation | MassTransit |
| [OrderPro.Modules.Ordering.ArchitectureTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ArchitectureTests/OrderPro.Modules.Ordering.ArchitectureTests.csproj>) | OrderPro.Modules.Ordering.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Ordering.ContractTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.ContractTests/OrderPro.Modules.Ordering.ContractTests.csproj>) | OrderPro.Modules.Ordering.Application، OrderPro.Modules.Ordering.Presentation | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Ordering.IntegrationTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.IntegrationTests/OrderPro.Modules.Ordering.IntegrationTests.csproj>) | OrderPro.Modules.Ordering.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Ordering.UnitTests.csproj](<../../../src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/OrderPro.Modules.Ordering.UnitTests.csproj>) | OrderPro.Modules.Ordering.Application، OrderPro.Modules.Ordering.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.Pricing.Application.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Application/OrderPro.Modules.Pricing.Application.csproj>) | OrderPro.Modules.Pricing.Domain، OrderPro.Modules.Pricing.IntegrationEvents، OrderPro.BuildingBlocks.Application، OrderPro.Modules.Catalog.PublicApi، OrderPro.Modules.Customers.PublicApi | — |
| [OrderPro.Modules.Pricing.Domain.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Domain/OrderPro.Modules.Pricing.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Pricing.Infrastructure.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/OrderPro.Modules.Pricing.Infrastructure.csproj>) | OrderPro.Modules.Pricing.Application، OrderPro.Modules.Pricing.Presentation، OrderPro.Modules.Pricing.PublicApi، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http.Resilience |
| [OrderPro.Modules.Pricing.IntegrationEvents.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.IntegrationEvents/OrderPro.Modules.Pricing.IntegrationEvents.csproj>) | OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.Pricing.Presentation.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Presentation/OrderPro.Modules.Pricing.Presentation.csproj>) | OrderPro.Modules.Pricing.Application، OrderPro.BuildingBlocks.Presentation | — |
| [OrderPro.Modules.Pricing.PublicApi.csproj](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.PublicApi/OrderPro.Modules.Pricing.PublicApi.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.Pricing.ArchitectureTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ArchitectureTests/OrderPro.Modules.Pricing.ArchitectureTests.csproj>) | OrderPro.Modules.Pricing.Infrastructure | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |
| [OrderPro.Modules.Pricing.ContractTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.ContractTests/OrderPro.Modules.Pricing.ContractTests.csproj>) | OrderPro.Modules.Pricing.Application، OrderPro.Modules.Pricing.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Pricing.IntegrationTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.IntegrationTests/OrderPro.Modules.Pricing.IntegrationTests.csproj>) | OrderPro.Modules.Pricing.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.Pricing.UnitTests.csproj](<../../../src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/OrderPro.Modules.Pricing.UnitTests.csproj>) | OrderPro.Modules.Pricing.Domain | xunit.v3.mtp-v2 |
| [OrderPro.Modules.SalesAi.Application.csproj](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Application/OrderPro.Modules.SalesAi.Application.csproj>) | OrderPro.Modules.SalesAi.Domain، OrderPro.BuildingBlocks.Application | — |
| [OrderPro.Modules.SalesAi.Domain.csproj](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Domain/OrderPro.Modules.SalesAi.Domain.csproj>) | OrderPro.BuildingBlocks.Domain | — |
| [OrderPro.Modules.SalesAi.Infrastructure.csproj](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/OrderPro.Modules.SalesAi.Infrastructure.csproj>) | OrderPro.Modules.SalesAi.Application، OrderPro.Modules.SalesAi.Presentation، OrderPro.BuildingBlocks.Infrastructure | Microsoft.Extensions.Http |
| [OrderPro.Modules.SalesAi.Presentation.csproj](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Presentation/OrderPro.Modules.SalesAi.Presentation.csproj>) | OrderPro.Modules.SalesAi.Application، OrderPro.BuildingBlocks.Presentation، OrderPro.BuildingBlocks.Infrastructure | — |
| [OrderPro.Modules.SalesAi.ArchitectureTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ArchitectureTests/OrderPro.Modules.SalesAi.ArchitectureTests.csproj>) | OrderPro.Modules.SalesAi.Application، OrderPro.Modules.SalesAi.Presentation، OrderPro.Modules.SalesAi.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.SalesAi.ContractTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.ContractTests/OrderPro.Modules.SalesAi.ContractTests.csproj>) | OrderPro.Modules.SalesAi.Application، OrderPro.Modules.SalesAi.Presentation | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.SalesAi.IntegrationTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.IntegrationTests/OrderPro.Modules.SalesAi.IntegrationTests.csproj>) | OrderPro.Modules.SalesAi.Infrastructure | xunit.v3.mtp-v2، FluentAssertions |
| [OrderPro.Modules.SalesAi.UnitTests.csproj](<../../../src/Modules/SalesAi/tests/OrderPro.Modules.SalesAi.UnitTests/OrderPro.Modules.SalesAi.UnitTests.csproj>) | OrderPro.Modules.SalesAi.Domain، OrderPro.Modules.SalesAi.Application، OrderPro.Modules.SalesAi.Infrastructure | xunit.v3.mtp-v2 |
| [OrderPro.ArchitectureTests.csproj](<../../../tests/OrderPro.ArchitectureTests/OrderPro.ArchitectureTests.csproj>) | OrderPro.Api | FluentAssertions، NetArchTest.Rules، xunit.v3.mtp-v2 |

نسخه‌های مرکزی در [Directory.Packages.props](<../../../Directory.Packages.props>) ثبت شده‌اند. dependencyهای transitive از assets و feed بررسی نشده‌اند.

## DbContext واقعی

- [AssistantDbContext.cs](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/Database/AssistantDbContext.cs>)
- [CatalogDbContext.cs](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Database/CatalogDbContext.cs>)
- [CustomersDbContext.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Database/CustomersDbContext.cs>)
- [DataImportDbContext.cs](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Database/DataImportDbContext.cs>)
- [EngagementDbContext.cs](<../../../src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/Database/EngagementDbContext.cs>)
- [FieldSalesDbContext.cs](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/Database/FieldSalesDbContext.cs>)
- [FinanceDbContext.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Database/FinanceDbContext.cs>)
- [IdentityDbContext.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Database/IdentityDbContext.cs>)
- [InventoryDbContext.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Database/InventoryDbContext.cs>)
- [MarketingIntelDbContext.cs](<../../../src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/Database/MarketingIntelDbContext.cs>)
- [NotificationDbContext.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Database/NotificationDbContext.cs>)
- [OrderingDbContext.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Database/OrderingDbContext.cs>)
- [PricingDbContext.cs](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Database/PricingDbContext.cs>)
- [SalesAiDbContext.cs](<../../../src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/Database/SalesAiDbContext.cs>)

## Job و Worker تعریف‌شده

- [AssistantRetentionJob.cs](<../../../src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/Jobs/AssistantRetentionJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ApplyImportJob.cs](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Apply/ApplyImportJob.cs>)
- [ExtractEtlJob.cs](<../../../src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/Extract/ExtractEtlJob.cs>)
- [VisitorGpsReminderJob.cs](<../../../src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/Notifications/VisitorGpsReminderJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ProcessDeliveriesJob.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/DeliveryJobs/ProcessDeliveriesJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessInboxJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Inbox/ProcessInboxJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ProcessOutboxJob.cs>)
- [ReconcileDiscountReservationsJob.cs](<../../../src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/Outbox/ReconcileDiscountReservationsJob.cs>)
- [ProcessOutboxJob.cs](<../../../src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/Outbox/ProcessOutboxJob.cs>)

فهرست تعریف‌ها شامل مواردی است که ثبت اجرایی‌شان باید در Module بررسی شود. گزارش HTML قبلی برای مقایسه با graph جاری مرور شد. تصمیم الزام‌آور از ADR و قواعد جاری استخراج شده است. [docs/backend-architecture-review.html](<../../../docs/backend-architecture-review.html>)
