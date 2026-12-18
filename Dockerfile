# Bot image. Built for the host architecture (arm64 on Oracle Ampere, amd64 locally).
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/AbobaRadio.Core/AbobaRadio.Core.csproj src/AbobaRadio.Core/
COPY src/AbobaRadio.Data/AbobaRadio.Data.csproj src/AbobaRadio.Data/
COPY src/AbobaRadio.Station/AbobaRadio.Station.csproj src/AbobaRadio.Station/
COPY src/AbobaRadio.Telegram/AbobaRadio.Telegram.csproj src/AbobaRadio.Telegram/
COPY src/AbobaRadio.Server/AbobaRadio.Server.csproj src/AbobaRadio.Server/
RUN dotnet restore src/AbobaRadio.Server/AbobaRadio.Server.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/AbobaRadio.Server/AbobaRadio.Server.csproj \
    -a $TARGETARCH -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG TARGETARCH
# yt-dlp breaks when sites change: bump this to the latest release and rebuild (D-017).
ARG YT_DLP_VERSION=2026.12.12
WORKDIR /app

# ffmpeg converts downloads to MP3; yt-dlp is the standalone release binary for the platform.
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg ca-certificates curl \
    && case "$TARGETARCH" in arm64) asset=yt-dlp_linux_aarch64 ;; *) asset=yt-dlp_linux ;; esac \
    && curl -fsSL -o /usr/local/bin/yt-dlp "https://github.com/yt-dlp/yt-dlp/releases/download/${YT_DLP_VERSION}/${asset}" \
    && chmod +x /usr/local/bin/yt-dlp \
    && apt-get purge -y curl && apt-get autoremove -y \
    && rm -rf /var/lib/apt/lists/*

# Volumes mounted here inherit this ownership, so the non-root user can write.
RUN mkdir -p /data /media && chown $APP_UID:$APP_UID /data /media

COPY --from=build /app .

# The aspnet image already listens on port 8080 (ASPNETCORE_HTTP_PORTS).
ENV Storage__DatabasePath=/data/abobaradio.db \
    Storage__MediaPath=/media

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AbobaRadio.Server.dll"]
