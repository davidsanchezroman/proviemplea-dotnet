FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ProviEmplea.Api.csproj .
RUN dotnet restore
COPY . .

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Directorio de comprobantes con dueño "app": el volumen hereda estos permisos al crearse.
RUN mkdir -p /app/uploads/comprobantes && chown -R $APP_UID /app/uploads
USER $APP_UID
ENTRYPOINT ["dotnet", "ProviEmplea.Api.dll"]
