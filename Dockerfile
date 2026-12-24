# Static pages. Writes HTML and assets into the app's folders, see site/astro.config.mjs
FROM node:24-alpine AS site
WORKDIR /source/site

COPY --link site/package.json site/package-lock.json ./
RUN npm ci

COPY --link site/ ./
# The pages share fonts, images and CSS variables with the app
COPY --link src/web/Jordnaer/wwwroot/ ../src/web/Jordnaer/wwwroot/
RUN npm run build

# https://github.com/dotnet/dotnet-docker/blob/main/samples/README.md
FROM mcr.microsoft.com/dotnet/sdk:11.0-azurelinux3.0 AS build
WORKDIR /source

ARG PROJECT=src/web/Jordnaer/Jordnaer.csproj

# Copy solution file and all project files for restore
COPY --link Jordnaer.sln .
COPY --link Directory.Build.props .
COPY --link src/web/Jordnaer/*.csproj src/web/Jordnaer/
COPY --link src/shared/Jordnaer.Shared/*.csproj src/shared/Jordnaer.Shared/

# Restore dependencies
RUN dotnet restore "${PROJECT}"

# Copy all source files
COPY --link src/ src/
COPY --link --from=site /source/src/web/Jordnaer/StaticPages/ src/web/Jordnaer/StaticPages/
COPY --link --from=site /source/src/web/Jordnaer/wwwroot/_astro/ src/web/Jordnaer/wwwroot/_astro/

# Build argument for version
ARG VERSION=1.0.0

# Publish app
RUN dotnet publish "${PROJECT}" --no-restore -c Release -o /app -p:InformationalVersion="${VERSION}"

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:11.0-azurelinux3.0

RUN tdnf install -y curl && tdnf clean all

EXPOSE 8080
WORKDIR /app
COPY --link --from=build /app .

HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=3 \
    CMD curl -f http://localhost:8080/alive || exit 1

ENTRYPOINT ["dotnet", "Jordnaer.dll"]
