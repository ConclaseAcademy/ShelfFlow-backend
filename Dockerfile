
# STAGE 1: BUILD
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copy the project file
COPY ShelfFlow.API/*.csproj ./ShelfFlow.API/

# Restore NuGet dependencies
RUN dotnet restore ShelfFlow.API/ShelfFlow.API.csproj

# Copy the remaining source code
COPY . ./

# Move into the API project folder
WORKDIR /src/ShelfFlow.API

# Publish the application
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false


# STAGE 2: FINAL RUNTIME
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

# Copy published files from the build stage
COPY --from=build /app/publish .

# Application port
EXPOSE 8080

# Configure ASP.NET Core port
ENV ASPNETCORE_HTTP_PORTS=8080

# Start the application
ENTRYPOINT ["dotnet", "ShelfFlow.API.dll"]
