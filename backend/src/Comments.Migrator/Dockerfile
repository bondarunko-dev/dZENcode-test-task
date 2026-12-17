FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build

WORKDIR /src

COPY global.json ./
COPY Directory.Build.props ./
COPY Directory.Packages.props ./

COPY src/Comments.Domain/Comments.Domain.csproj src/Comments.Domain/
COPY src/Comments.Application/Comments.Application.csproj src/Comments.Application/
COPY src/Comments.Infrastructure/Comments.Infrastructure.csproj src/Comments.Infrastructure/
COPY src/Comments.Migrator/Comments.Migrator.csproj src/Comments.Migrator/

RUN dotnet restore src/Comments.Migrator/Comments.Migrator.csproj

COPY src/ src/

RUN dotnet publish src/Comments.Migrator/Comments.Migrator.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:11.0.1 AS final

WORKDIR /app

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "Comments.Migrator.dll"]