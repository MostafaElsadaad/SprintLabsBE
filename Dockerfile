#See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
USER app
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

ENV ASPNETCORE_URLS=http://0.0.0.0:8080

# Production's legacy builder runs natively on ARM64 and does not supply BuildKit's platform arguments.
FROM --platform=${BUILDPLATFORM:-linux/arm64} mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
ARG TARGETARCH
WORKDIR /src
COPY . .
RUN dotnet restore "./API/API.csproj" ${TARGETARCH:+-a $TARGETARCH}
WORKDIR "/src/API"
RUN dotnet build "./API.csproj" -c $BUILD_CONFIGURATION ${TARGETARCH:+-a $TARGETARCH} --no-restore -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG TARGETARCH
RUN dotnet publish "./API.csproj" -c $BUILD_CONFIGURATION ${TARGETARCH:+-a $TARGETARCH} --no-restore -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "API.dll"]
