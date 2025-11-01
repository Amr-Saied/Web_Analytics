# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files
COPY ["WebAnalytics.Api/WebAnalytics.Api.csproj", "WebAnalytics.Api/"]
COPY ["WebAnalytics.Shared/WebAnalytics.Shared.csproj", "WebAnalytics.Shared/"]

# Restore dependencies
RUN dotnet restore "WebAnalytics.Api/WebAnalytics.Api.csproj"

# Copy all source files
COPY . .

# Build the project
WORKDIR "/src/WebAnalytics.Api"
RUN dotnet build "WebAnalytics.Api.csproj" -c Release -o /app/build

# Publish stage
FROM build AS publish
RUN dotnet publish "WebAnalytics.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 80
EXPOSE 443

# Install curl for Docker healthcheck
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

# Copy published files
COPY --from=publish /app/publish .

# Set environment
ENV ASPNETCORE_URLS=http://+:80

ENTRYPOINT ["dotnet", "WebAnalytics.Api.dll"]

