# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files for restore
COPY ModularTemplate.Api.sln ./
COPY src/Api/Shared/*.csproj ./src/Api/Shared/
COPY src/Api/Host.SampleShipments/*.csproj ./src/Api/Host.SampleShipments/
COPY src/Common/Domain/*.csproj ./src/Common/Domain/
COPY src/Common/Application/*.csproj ./src/Common/Application/
COPY src/Common/Infrastructure/*.csproj ./src/Common/Infrastructure/
COPY src/Common/Presentation/*.csproj ./src/Common/Presentation/
COPY src/Modules/SampleShipments/Domain/*.csproj ./src/Modules/SampleShipments/Domain/
COPY src/Modules/SampleShipments/Application/*.csproj ./src/Modules/SampleShipments/Application/
COPY src/Modules/SampleShipments/Infrastructure/*.csproj ./src/Modules/SampleShipments/Infrastructure/
COPY src/Modules/SampleShipments/Presentation/*.csproj ./src/Modules/SampleShipments/Presentation/
COPY src/Modules/SampleShipments/IntegrationEvents/*.csproj ./src/Modules/SampleShipments/IntegrationEvents/
COPY src/Modules/SampleOrders/IntegrationEvents/*.csproj ./src/Modules/SampleOrders/IntegrationEvents/

# Restore dependencies
RUN dotnet restore src/Api/Host.SampleShipments/ModularTemplate.Api.SampleShipments.csproj

# Copy everything else
COPY . .

# Build and publish
RUN dotnet publish src/Api/Host.SampleShipments/ModularTemplate.Api.SampleShipments.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Create non-root user for security
RUN adduser --disabled-password --gecos "" appuser && chown -R appuser /app
USER appuser

# Copy published app
COPY --from=build /app/publish .

# Expose port
EXPOSE 8080

# Set environment variables
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "ModularTemplate.Api.SampleShipments.dll"]
