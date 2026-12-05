# ===== Build context là thư mục src/ =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Event.Contracts/Event.Contracts.csproj Event.Contracts/
COPY Dashboard.Service/Dashboard.Service.csproj Dashboard.Service/
RUN dotnet restore Dashboard.Service/Dashboard.Service.csproj

COPY Event.Contracts/ Event.Contracts/
COPY Dashboard.Service/ Dashboard.Service/
RUN dotnet publish Dashboard.Service/Dashboard.Service.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Dashboard.Service.dll"]
