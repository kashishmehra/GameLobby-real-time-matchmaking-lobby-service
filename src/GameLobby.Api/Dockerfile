# Build context is the repository root: docker build -f src/GameLobby.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY GameLobby.sln ./
COPY src/GameLobby.Domain/GameLobby.Domain.csproj src/GameLobby.Domain/
COPY src/GameLobby.Infrastructure/GameLobby.Infrastructure.csproj src/GameLobby.Infrastructure/
COPY src/GameLobby.Api/GameLobby.Api.csproj src/GameLobby.Api/
RUN dotnet restore src/GameLobby.Api/GameLobby.Api.csproj

COPY src/ src/
RUN dotnet publish src/GameLobby.Api/GameLobby.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "GameLobby.Api.dll"]
