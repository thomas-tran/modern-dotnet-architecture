# Build from the sample folder: docker build -f src/ServiceMind.ServiceDesk/Dockerfile .
FROM node:22-bookworm-slim AS workspace
WORKDIR /source/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json NuGet.Config Directory.Build.props Directory.Packages.props ./
COPY src/ServiceMind.ServiceDesk/ServiceMind.ServiceDesk.csproj src/ServiceMind.ServiceDesk/
RUN dotnet restore src/ServiceMind.ServiceDesk/ServiceMind.ServiceDesk.csproj
COPY src/ServiceMind.ServiceDesk/ src/ServiceMind.ServiceDesk/
COPY --from=workspace /source/src/ServiceMind.ServiceDesk/wwwroot/workspace/ src/ServiceMind.ServiceDesk/wwwroot/workspace/
RUN dotnet publish src/ServiceMind.ServiceDesk/ServiceMind.ServiceDesk.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN mkdir /data && chown "$APP_UID" /data
COPY --from=build /app/ .
USER $APP_UID
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 Demo__Container=true Demo__Data=/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "ServiceMind.ServiceDesk.dll"]
