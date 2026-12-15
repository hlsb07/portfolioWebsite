FROM mcr.microsoft.com/dotnet/sdk:10.0.302 AS build
WORKDIR /src
COPY global.json ./
COPY backend/PortfolioAnalytics/PortfolioAnalytics.csproj backend/PortfolioAnalytics/packages.lock.json backend/PortfolioAnalytics/
RUN dotnet restore backend/PortfolioAnalytics/PortfolioAnalytics.csproj --locked-mode
COPY backend/PortfolioAnalytics/ backend/PortfolioAnalytics/
RUN dotnet publish backend/PortfolioAnalytics/PortfolioAnalytics.csproj -c Release --no-restore -o /out /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
RUN apt-get update && apt-get install -y --no-install-recommends curl ca-certificates && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /var/lib/portfolio/keys && chown -R app:app /var/lib/portfolio && chmod 700 /var/lib/portfolio/keys
WORKDIR /app
COPY --from=build /out/ ./
USER app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s CMD curl --fail --silent http://localhost:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "PortfolioAnalytics.dll"]
