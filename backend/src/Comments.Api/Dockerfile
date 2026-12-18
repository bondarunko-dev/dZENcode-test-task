# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build

WORKDIR /src

# Copy shared build configuration
COPY global.json .
COPY Directory.Build.props .
COPY Directory.Packages.props .

# Copy project files
COPY src/Comments.Domain/Comments.Domain.csproj src/Comments.Domain/
COPY src/Comments.Application/Comments.Application.csproj src/Comments.Application/
COPY src/Comments.Infrastructure/Comments.Infrastructure.csproj src/Comments.Infrastructure/
COPY src/Comments.Api/Comments.Api.csproj src/Comments.Api/

# Restore NuGet packages
RUN dotnet restore src/Comments.Api/Comments.Api.csproj

# Copy source code
COPY src/ src/

# Publish application
RUN dotnet publish src/Comments.Api/Comments.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0.1 AS runtime

# Fonts required for CAPTCHA image generation
RUN apt-get update \
    && apt-get install -y --no-install-recommends fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "Comments.Api.dll"]