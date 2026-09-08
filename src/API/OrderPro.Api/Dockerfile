FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER app
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG configuration=Release
WORKDIR /src
COPY ["Directory.Build.props", "."]
COPY ["Directory.Packages.props", "."]
COPY ["src/API/OrderPro.Api/OrderPro.Api.csproj", "src/API/OrderPro.Api/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Domain/OrderPro.BuildingBlocks.Domain.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Domain/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Application/OrderPro.BuildingBlocks.Application.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Application/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/OrderPro.BuildingBlocks.Infrastructure.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Infrastructure/"]
COPY ["src/BuildingBlocks/OrderPro.BuildingBlocks.Presentation/OrderPro.BuildingBlocks.Presentation.csproj", "src/BuildingBlocks/OrderPro.BuildingBlocks.Presentation/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/OrderPro.Modules.Identity.Domain.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Domain/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Application/OrderPro.Modules.Identity.Application.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Application/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/OrderPro.Modules.Identity.Infrastructure.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Infrastructure/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/OrderPro.Modules.Identity.Presentation.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.Presentation/"]
COPY ["src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/OrderPro.Modules.Identity.IntegrationEvents.csproj", "src/Modules/Identity/src/OrderPro.Modules.Identity.IntegrationEvents/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/OrderPro.Modules.Customers.Domain.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Domain/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Application/OrderPro.Modules.Customers.Application.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Application/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/OrderPro.Modules.Customers.Infrastructure.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Infrastructure/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/OrderPro.Modules.Customers.Presentation.csproj", "src/Modules/Customers/src/OrderPro.Modules.Customers.Presentation/"]
COPY ["src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/OrderPro.Modules.Customers.IntegrationEvents.csproj","src/Modules/Customers/src/OrderPro.Modules.Customers.IntegrationEvents/"]
RUN dotnet restore "./src/API/OrderPro.Api/OrderPro.Api.csproj"
COPY . .
WORKDIR "/src/src/API/OrderPro.Api"
RUN dotnet build "./OrderPro.Api.csproj" -c $configuration -o /app/build

FROM build AS publish
ARG configuration=Release
RUN dotnet publish "./OrderPro.Api.csproj" -c $configuration -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "OrderPro.Api.dll"]
