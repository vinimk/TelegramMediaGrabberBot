#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM alpine:3.22 AS base

RUN apk add --no-cache \
        ca-certificates \
        deno \
        ffmpeg \
        icu-libs \
        libgcc \
        libssl3 \
        libstdc++ \
        python3 \
        tzdata

RUN python3 -m venv /opt/yt-dlp && \
    /opt/yt-dlp/bin/pip install --no-cache-dir "yt-dlp[default,curl-cffi]" gallery-dl && \
    ln -s /opt/yt-dlp/bin/yt-dlp /usr/local/bin/yt-dlp && \
    ln -s /opt/yt-dlp/bin/gallery-dl /usr/local/bin/gallery-dl

ENV INSTAGRAM_COOKIE_FILE=/app/data/instagram-cookies.txt
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
RUN apk add --no-cache clang build-base zlib-dev
WORKDIR /src
COPY ["src/TelegramMediaGrabberBot/TelegramMediaGrabberBot.csproj", "TelegramMediaGrabberBot/"]
COPY ["src/TelegramMediaGrabberBot/CarpaNet.BuildTasks.targets", "TelegramMediaGrabberBot/"]
COPY ["nuget.config", "."]
COPY ["Directory.Build.props", "."]
COPY ["Directory.Packages.props", "."]

RUN dotnet restore "./TelegramMediaGrabberBot/TelegramMediaGrabberBot.csproj"

ARG BUILD_CONFIGURATION=Release
COPY ["src/TelegramMediaGrabberBot", "TelegramMediaGrabberBot/"]
WORKDIR "/src"

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG TARGETARCH
RUN ARCH="${TARGETARCH:-$(uname -m)}" && \
    case "$ARCH" in \
        amd64|x86_64) RID=linux-musl-x64 ;; \
        arm64|aarch64) RID=linux-musl-arm64 ;; \
        *) echo "Unsupported Docker target architecture: $ARCH" >&2; exit 1 ;; \
    esac && \
    dotnet publish "TelegramMediaGrabberBot/TelegramMediaGrabberBot.csproj" -c "$BUILD_CONFIGURATION" -r "$RID" -o /app/publish -p:PublishAot=true -p:UseAppHost=true --verbosity normal

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish/TelegramMediaGrabberBot /app/publish/appsettings.json ./
ENTRYPOINT ["./TelegramMediaGrabberBot"]

FROM base AS local
WORKDIR /src
ENV DOTNET_USE_POLLING_FILE_WATCHER=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
COPY --from=build /usr/share/dotnet /usr/share/dotnet
COPY --from=build /src /src
ENTRYPOINT ["/usr/share/dotnet/dotnet", "watch", "run", "--project", "/src/TelegramMediaGrabberBot/TelegramMediaGrabberBot.csproj"]
