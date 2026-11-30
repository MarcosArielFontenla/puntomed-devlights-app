FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/ ./src/
RUN dotnet restore src/API/PuntoMed.API.csproj --locked-mode
RUN dotnet publish src/API/PuntoMed.API.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet PuntoMed.API.dll --urls http://0.0.0.0:${PORT:-8080}"]
