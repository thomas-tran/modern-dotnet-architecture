FROM node:22-bookworm-slim AS workspace
WORKDIR /source/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json NuGet.Config Directory.Build.props Directory.Packages.props ./
COPY src/ServiceMind.Demo/ServiceMind.Demo.csproj src/ServiceMind.Demo/
COPY src/Modules/Requests/ServiceMind.Requests.Contracts/ServiceMind.Requests.Contracts.csproj src/Modules/Requests/ServiceMind.Requests.Contracts/
COPY src/Modules/Requests/ServiceMind.Requests/ServiceMind.Requests.csproj src/Modules/Requests/ServiceMind.Requests/
COPY src/Modules/Fulfilment/ServiceMind.Fulfilment.Contracts/ServiceMind.Fulfilment.Contracts.csproj src/Modules/Fulfilment/ServiceMind.Fulfilment.Contracts/
COPY src/Modules/Fulfilment/ServiceMind.Fulfilment/ServiceMind.Fulfilment.csproj src/Modules/Fulfilment/ServiceMind.Fulfilment/
RUN dotnet restore src/ServiceMind.Demo/ServiceMind.Demo.csproj
COPY src/Modules/ src/Modules/
COPY src/ServiceMind.Demo/ src/ServiceMind.Demo/
COPY --from=workspace /source/src/ServiceMind.Demo/wwwroot/workspace/ src/ServiceMind.Demo/wwwroot/workspace/
RUN dotnet publish src/ServiceMind.Demo/ServiceMind.Demo.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN mkdir /data && chown "$APP_UID" /data
COPY --from=build /app/ .
USER $APP_UID
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 Demo__Container=true Demo__Data=/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "ServiceMind.Demo.dll"]
