# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project file first to leverage Docker layer caching for dependency restore
COPY ["dotnet-campus-canteen.csproj", "./"]
RUN dotnet restore "dotnet-campus-canteen.csproj"

# Copy the rest of the application files and publish
COPY . .
RUN dotnet publish "dotnet-campus-canteen.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Ensure SQLite can create and write the database, WAL, and lock files as non-root user
RUN mkdir -p /app/data && chown -R $APP_UID:$APP_UID /app

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

# Render exposes and injects the PORT environment variable (default: 10000)
ENV PORT=10000
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000

USER $APP_UID
ENTRYPOINT ["dotnet", "dotnet-campus-canteen.dll"]
