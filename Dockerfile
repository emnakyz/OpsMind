# Run it on loopback only: docker run --rm -p 127.0.0.1:8080:8080 opsmind
# Host filtering answers localhost and 127.0.0.1 and rejects every other name.

# Web client. Node.js 24 LTS on Debian 13.
FROM node:26.15.1-trixie-slim@sha256:a74d637856659a6f5bb7e8e815a0c9c0be1901711ae0d0279c1e8a53e8d0c27e AS web
WORKDIR /repo/web
COPY web/package.json web/package-lock.json web/.npmrc ./
RUN npm ci
COPY web/ ./
RUN npm run build

# API host. .NET SDK 10.0.405, in the feature band that global.json allows.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
WORKDIR /repo
COPY .editorconfig Directory.Build.props Directory.Packages.props global.json ./
COPY src/ src/
COPY --from=web /repo/src/OpsMind.Api/wwwroot/ src/OpsMind.Api/wwwroot/
# The restore inside publish runs the NuGet vulnerability audit; any advisory fails the image build.
RUN dotnet publish src/OpsMind.Api --configuration Release --output /app -p:UseAppHost=false

# ASP.NET Core 10.0.16, Ubuntu chiseled: no shell, no package manager, non-root.
# The "extra" variant contains ICU. Without it the API cannot create the Turkish culture and does not start.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra@sha256:d423e62cc92855b5bfcd0ddde7d03d11731d5e689ec82f7e93a1756302a400a8
WORKDIR /app
COPY --from=build /app ./
# Not ASPNETCORE_URLS: "Urls" in appsettings.json overrides it.
ENV URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "OpsMind.Api.dll"]
