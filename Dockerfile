#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS base

RUN set -x && \
    apt update && \
    apt install -y \
        wget \
        python3 \
        python3-pip \
        p7zip-full \
        curl

RUN set -x && \
    wget 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp' -P /tmp/yt-dlp/ && \
    chmod -R a+x /tmp/yt-dlp/* && \
    mv /tmp/yt-dlp/yt-dlp /usr/local/bin/ && \
    rm -rf /tmp/*

RUN set -x && \
    ARCH=`uname -m` && \
    if [ "$ARCH" = "x86_64" ]; then \
        wget -q 'https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-linux64-gpl.tar.xz' -O - | tar -xJ -C /tmp/ --one-top-level=ffmpeg && \
        chmod -R a+x /tmp/ffmpeg/* && \
        mv $(find /tmp/ffmpeg/* -name ffmpeg) /usr/local/bin/ && \
        mv $(find /tmp/ffmpeg/* -name ffprobe) /usr/local/bin/ && \
        mv $(find /tmp/ffmpeg/* -name ffplay) /usr/local/bin/ && \
        rm -rf /tmp/* ; \
    else \
        if [ "$ARCH" = "aarch64" ]; then ARCH='arm64'; fi && \
        wget -q "https://johnvansickle.com/ffmpeg/builds/ffmpeg-git-${ARCH}-static.tar.xz" -O - | tar -xJ -C /tmp/ --one-top-level=ffmpeg && \
        chmod -R a+x /tmp/ffmpeg/* && \
        mv $(find /tmp/ffmpeg/* -name ffmpeg) /usr/local/bin/ && \
        mv $(find /tmp/ffmpeg/* -name ffprobe) /usr/local/bin/ && \
        rm -rf /tmp/* ; \
    fi

RUN set -x && \
    wget https://deno.land/install.sh  -P /tmp/deno/ && \
    sh /tmp/deno/install.sh

WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY ["TelegramMediaGrabberBot.csproj", "."]
COPY ["nuget.config", "."]
#COPY ["./NuGet", "./NuGet"]

RUN dotnet restore "./TelegramMediaGrabberBot.csproj"

ARG BUILD_CONFIGURATION=Release
COPY . .
WORKDIR "/src/."
RUN dotnet build "TelegramMediaGrabberBot.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG TARGETARCH
RUN case "$TARGETARCH" in \
        amd64) RID=linux-x64 ;; \
        arm64) RID=linux-arm64 ;; \
        *) echo "Unsupported Docker target architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac && \
    dotnet publish "TelegramMediaGrabberBot.csproj" -c "$BUILD_CONFIGURATION" -r "$RID" -o /app/publish -p:PublishAot=true -p:UseAppHost=true

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["./TelegramMediaGrabberBot"]