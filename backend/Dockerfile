# مرحله ۱: بیلد و Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# کپی فایل‌های csproj برای کش شدن Restore
COPY src/ChaosParty.Domain/ChaosParty.Domain.csproj src/ChaosParty.Domain/
COPY src/ChaosParty.Application/ChaosParty.Application.csproj src/ChaosParty.Application/
COPY src/ChaosParty.Infrastructure/ChaosParty.Infrastructure.csproj src/ChaosParty.Infrastructure/
COPY src/ChaosParty.Api/ChaosParty.Api.csproj src/ChaosParty.Api/

RUN dotnet restore src/ChaosParty.Api/ChaosParty.Api.csproj

# کپی کل سورس و Publish
COPY src/ src/
RUN dotnet publish src/ChaosParty.Api/ChaosParty.Api.csproj -c Release -o /app/publish --no-restore

# مرحله ۲: ایمیج سبک Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .
# اطمینان از وجود پوشه App_Data برای فایل‌های runtime
RUN mkdir -p /app/App_Data

ENV ASPNETCORE_ENVIRONMENT=Production

# Render پورت را در متغیر محیطی PORT می‌دهد (پیش‌فرض 8080)
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet ChaosParty.Api.dll"]