FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/KSEMatch.Web/KSEMatch.Web.csproj src/KSEMatch.Web/
COPY src/KSEMatch.Application/KSEMatch.Application.csproj src/KSEMatch.Application/
COPY src/KSEMatch.Infrastructure/KSEMatch.Infrastructure.csproj src/KSEMatch.Infrastructure/
COPY NuGet.Config ./
RUN dotnet restore src/KSEMatch.Web/KSEMatch.Web.csproj --configfile NuGet.Config
COPY src/ src/
RUN dotnet publish src/KSEMatch.Web/KSEMatch.Web.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "KSEMatch.Web.dll"]
