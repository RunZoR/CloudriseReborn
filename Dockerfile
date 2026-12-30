# The server for Linux containers. No game data inside: see docs/HOSTING.md for the game pack it needs.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/CloudriseReborn.csproj server/
RUN dotnet restore server
COPY server server
RUN dotnet publish server -c Release --no-restore -p:DebugType=none -o /app

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /cloudrise
COPY LICENSE server.example.json ./
COPY bosses bosses
COPY --from=build /app app
# Created here so that a new volume belongs to the user of the server, who is not root.
RUN mkdir -p data/content && chown -R $APP_UID data
# With this file the server makes data/content itself whenever a new version needs it. It is mounted, never part of the image.
ENV CLOUDRISE_PACK=/cloudrise/game/game.pack
USER $APP_UID
EXPOSE 8001 8101
HEALTHCHECK --interval=30s --timeout=10s --start-period=15m CMD ["/cloudrise/app/CloudriseReborn", "--status", "--data", "/cloudrise/data"]
# Without --internet the server only listens inside its container, so nobody can connect by accident.
ENTRYPOINT ["/cloudrise/app/CloudriseReborn", "--data", "/cloudrise/data"]
