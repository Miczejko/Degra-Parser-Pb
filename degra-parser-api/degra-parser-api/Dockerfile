# See https://aka.ms/customizecontainer to learn how to customize the debug container and how Visual Studio uses this Dockerfile to build images for faster debugging.

# Base runtime stage, also used when running from VS in Fast mode (default for the Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# Build stage: restores and compiles the API project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["degra-parser-api/degra-parser-api/degra-parser-api.csproj", "degra-parser-api/degra-parser-api/"]
COPY ["parser/degra.parser/degra.parser/degra.parser.csproj", "parser/degra.parser/degra.parser/"]
RUN dotnet restore "./degra-parser-api/degra-parser-api/degra-parser-api.csproj"
COPY . .
WORKDIR "/src/degra-parser-api/degra-parser-api"
RUN dotnet build "./degra-parser-api.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Publish stage: produces the output copied into the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./degra-parser-api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Final stage: used in production and when running from VS in Regular mode (default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "degra-parser-api.dll"]