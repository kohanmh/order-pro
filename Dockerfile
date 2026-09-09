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