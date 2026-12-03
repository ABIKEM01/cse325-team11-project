# Builds and runs ServeTogether in a container (used for the Render deployment).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ServeTogether/ServeTogether.csproj ServeTogether/
RUN dotnet restore ServeTogether/ServeTogether.csproj
COPY ServeTogether/ ServeTogether/
RUN dotnet publish ServeTogether/ServeTogether.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
# SQLite database lives here; the app creates and migrates it on startup.
RUN mkdir -p /app/Data
ENV ASPNETCORE_URLS=http://+:8080 \
    ConnectionStrings__DefaultConnection="DataSource=/app/Data/app.db;Cache=Shared"
EXPOSE 8080
ENTRYPOINT ["dotnet", "ServeTogether.dll"]
