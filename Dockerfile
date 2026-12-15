FROM  harbor.pakhshmart.com/base-images/dotnet-sdk:10.0 AS build
WORKDIR /orderproservice
ARG path
ARG type
ARG project

COPY ./Nuget.config /root/.nuget/NuGet.Config

COPY ["Directory.Build.props", "."]
COPY ["Directory.Packages.props", "."]
COPY ["src/API/OrderPro.Api/OrderPro.Api.csproj", "src/API/OrderPro.Api/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Domain/OrderPro.BuildingBlocks.Domain.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Domain/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Application/OrderPro.BuildingBlocks.Application.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Application/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/OrderPro.BuildingBlocks.Infrastructure.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Presentation/OrderPro.BuildingBlocks.Presentation.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Presentation/"]

COPY ["src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/OrderPro.Modules.Catalog.Application.csproj", "src/Modules/Catalog/src/OrderPro.Modules.Catalog.Application/"]
COPY ["src/Modules/Catalog/src/OrderPro.Modules.Catalog.Domain/OrderPro.Modules.Catalog.Domain.csproj", "src/Modules/Catalog/src/OrderPro.Modules.Catalog.Domain/"]
COPY ["src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/OrderPro.Modules.Catalog.Infrastructure.csproj", "src/Modules/Catalog/src/OrderPro.Modules.Catalog.Infrastructure/"]
COPY ["src/Modules/Catalog/src/OrderPro.Modules.Catalog.Presentation/OrderPro.Modules.Catalog.Presentation.csproj", "src/Modules/Catalog/src/OrderPro.Modules.Catalog.Presentation/"]
COPY ["src/Modules/Catalog/src/OrderPro.Modules.Catalog.PublicApi/OrderPro.Modules.Catalog.PublicApi.csproj","src/Modules/Catalog/src/OrderPro.Modules.Catalog.PublicApi/"]

COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Application/OrderPro.Modules.Customers.Application.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Application/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/OrderPro.Modules.Customers.Domain.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/OrderPro.Modules.Customers.IntegrationEvents.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/OrderPro.Modules.Customers.Presentation.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.PublicApi/OrderPro.Modules.Customers.PublicApi.csproj","src/Modules/Customers/src/OrderPro.Modules.Customers.PublicApi/"]

COPY ["src/Modules/Engagement/src/OrderPro.Modules.Engagement.Application/OrderPro.Modules.Engagement.Application.csproj", "src/Modules/Engagement/src/OrderPro.Modules.Engagement.Application/"]
COPY ["src/Modules/Engagement/src/OrderPro.Modules.Engagement.Domain/OrderPro.Modules.Engagement.Domain.csproj", "src/Modules/Engagement/src/OrderPro.Modules.Engagement.Domain/"]
COPY ["src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/OrderPro.Modules.Engagement.Infrastructure.csproj", "src/Modules/Engagement/src/OrderPro.Modules.Engagement.Infrastructure/"]
COPY ["src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/OrderPro.Modules.Engagement.Presentation.csproj", "src/Modules/Engagement/src/OrderPro.Modules.Engagement.Presentation/"]
COPY ["src/Modules/Engagement/src/OrderPro.Modules.Engagement.PublicApi/OrderPro.Modules.Engagement.PublicApi.csproj","src/Modules/Engagement/src/OrderPro.Modules.Engagement.PublicApi/"]

COPY ["src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/OrderPro.Modules.FieldSales.Application.csproj", "src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Application/"]
COPY ["src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Domain/OrderPro.Modules.FieldSales.Domain.csproj", "src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Domain/"]
COPY ["src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/OrderPro.Modules.FieldSales.Infrastructure.csproj", "src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/"]
COPY ["src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Presentation/OrderPro.Modules.FieldSales.Presentation.csproj", "src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Presentation/"]
COPY ["src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.PublicApi/OrderPro.Modules.FieldSales.PublicApi.csproj","src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.PublicApi/"]

COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.Application/OrderPro.Modules.Finance.Application.csproj", "src/Modules/Finance/src/OrderPro.Modules.Finance.Application/"]
COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.Domain/OrderPro.Modules.Finance.Domain.csproj", "src/Modules/Finance/src/OrderPro.Modules.Finance.Domain/"]
COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/OrderPro.Modules.Finance.Infrastructure.csproj", "src/Modules/Finance/src/OrderPro.Modules.Finance.Infrastructure/"]
COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.IntegrationEvents/OrderPro.Modules.Finance.IntegrationEvents.csproj","src/Modules/Finance/src/OrderPro.Modules.Finance.IntegrationEvents/"]
COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.Presentation/OrderPro.Modules.Finance.Presentation.csproj", "src/Modules/Finance/src/OrderPro.Modules.Finance.Presentation/"]
COPY ["src/Modules/Finance/src/OrderPro.Modules.Finance.PublicApi/OrderPro.Modules.Finance.PublicApi.csproj","src/Modules/Finance/src/OrderPro.Modules.Finance.PublicApi/"]

COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/OrderPro.Modules.Identity.Domain.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Application/OrderPro.Modules.Identity.Application.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Application/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/OrderPro.Modules.Identity.Infrastructure.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/OrderPro.Modules.Identity.Presentation.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/OrderPro.Modules.Identity.IntegrationEvents.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.PublicApi/OrderPro.Modules.Identity.PublicApi.csproj","src/Modules/Identity/src/OrderPro.Modules.Identity.PublicApi/"]


COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.Application/OrderPro.Modules.Inventory.Application.csproj", "src/Modules/Inventory/src/OrderPro.Modules.Inventory.Application/"]
COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.Domain/OrderPro.Modules.Inventory.Domain.csproj", "src/Modules/Inventory/src/OrderPro.Modules.Inventory.Domain/"]
COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/OrderPro.Modules.Inventory.Infrastructure.csproj", "src/Modules/Inventory/src/OrderPro.Modules.Inventory.Infrastructure/"]
COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.IntegrationEvents/OrderPro.Modules.Inventory.IntegrationEvents.csproj", "src/Modules/Inventory/src/OrderPro.Modules.Inventory.IntegrationEvents/"]
COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.Presentation/OrderPro.Modules.Inventory.Presentation.csproj", "src/Modules/Inventory/src/OrderPro.Modules.Inventory.Presentation/"]
COPY ["src/Modules/Inventory/src/OrderPro.Modules.Inventory.PublicApi/OrderPro.Modules.Inventory.PublicApi.csproj","src/Modules/Inventory/src/OrderPro.Modules.Inventory.PublicApi/"]

COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/OrderPro.Modules.Ordering.Application.csproj", "src/Modules/Ordering/src/OrderPro.Modules.Ordering.Application/"]
COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.Domain/OrderPro.Modules.Ordering.Domain.csproj", "src/Modules/Ordering/src/OrderPro.Modules.Ordering.Domain/"]
COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/OrderPro.Modules.Ordering.Infrastructure.csproj", "src/Modules/Ordering/src/OrderPro.Modules.Ordering.Infrastructure/"]
COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.IntegrationEvents/OrderPro.Modules.Ordering.IntegrationEvents.csproj", "src/Modules/Ordering/src/OrderPro.Modules.Ordering.IntegrationEvents/"]
COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.Presentation/OrderPro.Modules.Ordering.Presentation.csproj", "src/Modules/Ordering/src/OrderPro.Modules.Ordering.Presentation/"]
COPY ["src/Modules/Ordering/src/OrderPro.Modules.Ordering.PublicApi/OrderPro.Modules.Ordering.PublicApi.csproj","src/Modules/Ordering/src/OrderPro.Modules.Ordering.PublicApi/"]

COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.Application/OrderPro.Modules.Pricing.Application.csproj", "src/Modules/Pricing/src/OrderPro.Modules.Pricing.Application/"]
COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.Domain/OrderPro.Modules.Pricing.Domain.csproj", "src/Modules/Pricing/src/OrderPro.Modules.Pricing.Domain/"]
COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/OrderPro.Modules.Pricing.Infrastructure.csproj", "src/Modules/Pricing/src/OrderPro.Modules.Pricing.Infrastructure/"]
COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.IntegrationEvents/OrderPro.Modules.Pricing.IntegrationEvents.csproj", "src/Modules/Pricing/src/OrderPro.Modules.Pricing.IntegrationEvents/"]
COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.Presentation/OrderPro.Modules.Pricing.Presentation.csproj", "src/Modules/Pricing/src/OrderPro.Modules.Pricing.Presentation/"]
COPY ["src/Modules/Pricing/src/OrderPro.Modules.Pricing.PublicApi/OrderPro.Modules.Pricing.PublicApi.csproj","src/Modules/Pricing/src/OrderPro.Modules.Pricing.PublicApi/"]

COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.Application/OrderPro.Modules.Notification.Application.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.Application/"]
COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.Domain/OrderPro.Modules.Notification.Domain.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.Domain/"]
COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/OrderPro.Modules.Notification.Infrastructure.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.Infrastructure/"]
COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/OrderPro.Modules.Notification.Presentation.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.Presentation/"]
COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.PublicApi/OrderPro.Modules.Notification.PublicApi.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.PublicApi/"]
COPY ["src/Modules/Notification/src/OrderPro.Modules.Notification.IntegrationEvents/OrderPro.Modules.Notification.IntegrationEvents.csproj", "src/Modules/Notification/src/OrderPro.Modules.Notification.IntegrationEvents/"]

COPY ["src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Application/OrderPro.Modules.MarketingIntel.Application.csproj", "src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Application/"]
COPY ["src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Domain/OrderPro.Modules.MarketingIntel.Domain.csproj", "src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Domain/"]
COPY ["src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/OrderPro.Modules.MarketingIntel.Infrastructure.csproj", "src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Infrastructure/"]
COPY ["src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/OrderPro.Modules.MarketingIntel.Presentation.csproj", "src/Modules/MarketingIntel/src/OrderPro.Modules.MarketingIntel.Presentation/"]

COPY ["src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/OrderPro.Modules.Assistant.Application.csproj", "src/Modules/Assistant/src/OrderPro.Modules.Assistant.Application/"]
COPY ["src/Modules/Assistant/src/OrderPro.Modules.Assistant.Domain/OrderPro.Modules.Assistant.Domain.csproj", "src/Modules/Assistant/src/OrderPro.Modules.Assistant.Domain/"]
COPY ["src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/OrderPro.Modules.Assistant.Infrastructure.csproj", "src/Modules/Assistant/src/OrderPro.Modules.Assistant.Infrastructure/"]
COPY ["src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/OrderPro.Modules.Assistant.Presentation.csproj", "src/Modules/Assistant/src/OrderPro.Modules.Assistant.Presentation/"]

COPY ["src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Application/OrderPro.Modules.SalesAi.Application.csproj", "src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Application/"]
COPY ["src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Domain/OrderPro.Modules.SalesAi.Domain.csproj", "src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Domain/"]
COPY ["src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/OrderPro.Modules.SalesAi.Infrastructure.csproj", "src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Infrastructure/"]
COPY ["src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Presentation/OrderPro.Modules.SalesAi.Presentation.csproj", "src/Modules/SalesAi/src/OrderPro.Modules.SalesAi.Presentation/"]

COPY ["src/Modules/DataImport/src/OrderPro.Modules.DataImport.Application/OrderPro.Modules.DataImport.Application.csproj","src/Modules/DataImport/src/OrderPro.Modules.DataImport.Application/"]
COPY ["src/Modules/DataImport/src/OrderPro.Modules.DataImport.Domain/OrderPro.Modules.DataImport.Domain.csproj","src/Modules/DataImport/src/OrderPro.Modules.DataImport.Domain/"]
COPY ["src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/OrderPro.Modules.DataImport.Infrastructure.csproj","src/Modules/DataImport/src/OrderPro.Modules.DataImport.Infrastructure/"]


RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore --configfile=/root/.nuget/NuGet.Config $project

COPY . ./

RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish --no-restore $project -c $type -o /$path

FROM harbor.pakhshmart.com/base-images/dotnet-aspnet:10.0
WORKDIR /app
ARG path
ARG PORT

RUN apt-get update && apt-get install -y tzdata

ENV TZ=Asia/Tehran
RUN ln -snf /usr/share/zoneinfo/$TZ /etc/localtime && echo $TZ > /etc/timezone

COPY --from=build  /$path .

ENV ASPNETCORE_URLS=http://+:$PORT

ARG DeployFile

ENV variable=$DeployFile
CMD dotnet $variable
