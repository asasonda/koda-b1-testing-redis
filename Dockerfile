FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY ["src/KodaStore.Api/KodaStore.Api.csproj", "src/KodaStore.Api/"]
COPY ["src/KodaStore.Application/KodaStore.Application.csproj", "src/KodaStore.Application/"]
COPY ["src/KodaStore.Domain/KodaStore.Domain.csproj", "src/KodaStore.Domain/"]
COPY ["src/KodaStore.Infrastructure/KodaStore.Infrastructure.csproj", "src/KodaStore.Infrastructure/"]

RUN dotnet restore "src/KodaStore.Api/KodaStore.Api.csproj"

COPY src/ ./src

RUN dotnet publish "src/KodaStore.Api/KodaStore.Api.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=9099
EXPOSE 9099
USER $APP_UID
ENTRYPOINT ["dotnet", "KodaStore.Api.dll"]