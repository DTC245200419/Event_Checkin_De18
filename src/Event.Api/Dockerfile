# ===== Build context là thư mục src/ (để copy được Event.Contracts dùng chung) =====
# Build & publish bên trong container Linux → tránh Smart App Control chặn trên Windows.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy các .csproj trước để tận dụng cache của tầng restore.
COPY Event.Contracts/Event.Contracts.csproj Event.Contracts/
COPY Event.Api/Event.Api.csproj Event.Api/
RUN dotnet restore Event.Api/Event.Api.csproj

# Copy toàn bộ source rồi publish.
COPY Event.Contracts/ Event.Contracts/
COPY Event.Api/ Event.Api/
RUN dotnet publish Event.Api/Event.Api.csproj -c Release -o /app

# ===== Runtime: image gọn chỉ chứa ASP.NET runtime =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Event.Api.dll"]
