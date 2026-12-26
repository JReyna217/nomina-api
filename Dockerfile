# syntax=docker/dockerfile:1

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/NominaApi.Domain/NominaApi.Domain.csproj src/NominaApi.Domain/
COPY src/NominaApi.Application/NominaApi.Application.csproj src/NominaApi.Application/
COPY src/NominaApi.Infrastructure/NominaApi.Infrastructure.csproj src/NominaApi.Infrastructure/
COPY src/NominaApi.API/NominaApi.API.csproj src/NominaApi.API/
RUN dotnet restore src/NominaApi.API/NominaApi.API.csproj

COPY src/ src/
RUN dotnet publish src/NominaApi.API/NominaApi.API.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Usuario no root incluido en las imágenes oficiales de .NET
#USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "NominaApi.API.dll"]
