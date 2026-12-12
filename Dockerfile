# ---------- build
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/HIS.Web/HIS.Web.csproj src/HIS.Web/
RUN dotnet restore src/HIS.Web/HIS.Web.csproj
COPY src/ src/
RUN dotnet publish src/HIS.Web/HIS.Web.csproj -c Release -o /app/publish --no-restore

# ---------- runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    TZ=Asia/Ho_Chi_Minh \
    DataProtection__KeysPath=/app/keys
COPY --from=build /app/publish .
RUN mkdir -p /app/keys
EXPOSE 8080
ENTRYPOINT ["dotnet", "HIS.Web.dll"]
