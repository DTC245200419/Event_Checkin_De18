# ===== Build context là thư mục src/ =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Event.Contracts/Event.Contracts.csproj Event.Contracts/
COPY Audit.Worker/Audit.Worker.csproj Audit.Worker/
RUN dotnet restore Audit.Worker/Audit.Worker.csproj

COPY Event.Contracts/ Event.Contracts/
COPY Audit.Worker/ Audit.Worker/
RUN dotnet publish Audit.Worker/Audit.Worker.csproj -c Release -o /app

# Worker không cần ASP.NET → dùng image runtime .NET thường (gọn hơn).
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

ENTRYPOINT ["dotnet", "Audit.Worker.dll"]
