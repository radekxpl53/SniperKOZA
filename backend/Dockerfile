FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SniperKOZA.sln ./
COPY src/SniperKOZA.Api/SniperKOZA.Api.csproj src/SniperKOZA.Api/
COPY src/Shared/SniperKOZA.Shared/SniperKOZA.Shared.csproj src/Shared/SniperKOZA.Shared/
COPY src/Modules/SniperKOZA.Modules.Identity/SniperKOZA.Modules.Identity.csproj src/Modules/SniperKOZA.Modules.Identity/
COPY src/Modules/SniperKOZA.Modules.Squads/SniperKOZA.Modules.Squads.csproj src/Modules/SniperKOZA.Modules.Squads/
COPY src/Modules/SniperKOZA.Modules.Matches/SniperKOZA.Modules.Matches.csproj src/Modules/SniperKOZA.Modules.Matches/
COPY src/Modules/SniperKOZA.Modules.Billing/SniperKOZA.Modules.Billing.csproj src/Modules/SniperKOZA.Modules.Billing/
COPY tests/SniperKOZA.Modules.Matches.Tests/SniperKOZA.Modules.Matches.Tests.csproj tests/SniperKOZA.Modules.Matches.Tests/
COPY tests/SniperKOZA.Modules.Identity.Tests/SniperKOZA.Modules.Identity.Tests.csproj tests/SniperKOZA.Modules.Identity.Tests/
COPY tests/SniperKOZA.Modules.Squads.Tests/SniperKOZA.Modules.Squads.Tests.csproj tests/SniperKOZA.Modules.Squads.Tests/

RUN dotnet restore SniperKOZA.sln

COPY src/ src/
RUN dotnet publish src/SniperKOZA.Api/SniperKOZA.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SniperKOZA.Api.dll"]
