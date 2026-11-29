FROM mcr.microsoft.com/dotnet/sdk:8.0.428 AS build
WORKDIR /src
COPY ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj ScamRadar.Reports.Api/
RUN dotnet restore ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj
COPY ScamRadar.Reports.Api/ ScamRadar.Reports.Api/
RUN dotnet publish ScamRadar.Reports.Api/ScamRadar.Reports.Api.csproj \
    --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0.34 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "ScamRadar.Reports.Api.dll"]
