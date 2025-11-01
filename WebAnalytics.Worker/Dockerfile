# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files
COPY ["WebAnalytics.Worker/WebAnalytics.Worker.csproj", "WebAnalytics.Worker/"]
COPY ["WebAnalytics.Shared/WebAnalytics.Shared.csproj", "WebAnalytics.Shared/"]

# Restore dependencies
RUN dotnet restore "WebAnalytics.Worker/WebAnalytics.Worker.csproj"

# Copy all source files
COPY . .

# Build the project
WORKDIR "/src/WebAnalytics.Worker"
RUN dotnet build "WebAnalytics.Worker.csproj" -c Release -o /app/build

# Publish stage
FROM build AS publish
RUN dotnet publish "WebAnalytics.Worker.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Copy published files
COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "WebAnalytics.Worker.dll"]

