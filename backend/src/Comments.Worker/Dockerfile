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
COPY src/Comments.Worker/Comments.Worker.csproj src/Comments.Worker/

# Restore NuGet packages
RUN dotnet restore src/Comments.Worker/Comments.Worker.csproj

# Copy source code
COPY src/ src/

# Publish application
RUN dotnet publish src/Comments.Worker/Comments.Worker.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/runtime:11.0.1 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "Comments.Worker.dll"]
