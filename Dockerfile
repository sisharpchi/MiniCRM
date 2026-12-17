FROM node:24-bookworm-slim AS web
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY .config/dotnet-tools.json .config/
COPY backend/Directory.Build.props backend/
COPY backend/MiniCRM.Api/MiniCRM.Api.csproj backend/MiniCRM.Api/
COPY backend/MiniCRM.Domain/MiniCRM.Domain.csproj backend/MiniCRM.Domain/
COPY backend/MiniCRM.Application/MiniCRM.Application.csproj backend/MiniCRM.Application/
COPY backend/MiniCRM.Infrastructure/MiniCRM.Infrastructure.csproj backend/MiniCRM.Infrastructure/
RUN dotnet restore backend/MiniCRM.Api
COPY backend/ backend/
COPY --from=web /src/frontend/dist/ backend/MiniCRM.Api/wwwroot/
RUN dotnet publish backend/MiniCRM.Api -c Release --no-restore -o /out

FROM build AS migration-build
RUN dotnet tool restore
RUN ConnectionStrings__Default='Host=unused;Database=minicrm;Username=unused' \
    dotnet ef migrations script --idempotent --no-transactions --configuration Release --no-build \
      --project backend/MiniCRM.Infrastructure --startup-project backend/MiniCRM.Api --output /schema.sql

FROM postgres:17-alpine AS migrator
COPY --from=migration-build /schema.sql /schema.sql
COPY deploy/migrate.sh /usr/local/bin/minicrm-migrate
ENTRYPOINT ["/bin/sh", "/usr/local/bin/minicrm-migrate"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && install -d -o "$APP_UID" /var/lib/minicrm/keys
WORKDIR /app
COPY --from=build /out/ ./
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS="" ASPNETCORE_URLS=https://+:8443
EXPOSE 8443
HEALTHCHECK --interval=15s --timeout=5s --start-period=20s \
    CMD curl --insecure --fail --silent --max-time 3 --header "Host: ${PILOT_HOST:-localhost}" https://127.0.0.1:8443/health/ready || exit 1
ENTRYPOINT ["dotnet", "MiniCRM.Api.dll"]
