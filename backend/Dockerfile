# Imagen de la API. Contexto de construcción: backend/ (docker build -t prontopago-api backend).
# Etapa 1: compila con el SDK 8. Etapa 2: ejecuta con el runtime de ASP.NET 8, sin usuario root y sin secretos.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/ProntoPago.Domain/*.csproj src/ProntoPago.Domain/
COPY src/ProntoPago.Application/*.csproj src/ProntoPago.Application/
COPY src/ProntoPago.Infrastructure/*.csproj src/ProntoPago.Infrastructure/
COPY src/ProntoPago.Api/*.csproj src/ProntoPago.Api/
RUN dotnet restore src/ProntoPago.Api/ProntoPago.Api.csproj
COPY src/ src/
RUN dotnet publish src/ProntoPago.Api/ProntoPago.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# La imagen no trae contraseñas ni claves: ConnectionStrings__Default, PRONTOPAGO_JWT_SIGNING_KEY y PRONTOPAGO_SEED_PASSWORD llegan por variables de entorno.
ENV Urls=http://+:5080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 5080
# Usuario no root que ya trae la imagen de ASP.NET 8 (UID 1654).
USER app
# El comando de semilla sigue disponible: "docker run ... prontopago-api seed" (migra y carga el Anexo A).
ENTRYPOINT ["dotnet", "ProntoPago.Api.dll"]
