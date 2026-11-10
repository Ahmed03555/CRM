# syntax=docker/dockerfile:1.7
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Crm.Domain/Crm.Domain.csproj src/Crm.Domain/
COPY src/Crm.Application/Crm.Application.csproj src/Crm.Application/
COPY src/Crm.Infrastructure/Crm.Infrastructure.csproj src/Crm.Infrastructure/
COPY src/Crm.Worker/Crm.Worker.csproj src/Crm.Worker/
RUN --mount=type=cache,target=/root/.nuget/packages dotnet restore src/Crm.Worker/Crm.Worker.csproj

COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Crm.Worker/Crm.Worker.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# aspnet runtime: the worker uses SignalR (hub context) + data protection from the shared framework.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV DOTNET_gcServer=1
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Crm.Worker.dll"]
