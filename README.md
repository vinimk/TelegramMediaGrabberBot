# TelegramMediaGrabberBot

TelegramMediaGrabberBot downloads posts and media from supported providers and sends the content directly into Telegram chats or groups. It also improves delivery for providers whose native previews are broken or incomplete.
This project is configured to run in Docker, which provides yt-dlp and FFmpeg. The current default download routes use yt-dlp; gallery-dl remains in the image and codebase for future or specialized routing.

## Documentation

- [Deployment](docs/deployment.md)
- [Local development](docs/development.md)
- [Provider integration tests](docs/integration-tests.md)

# Usage and deployment

First, create a Telegram bot with @BotFather and make sure it is allowed to see group messages (configure the bot's privacy setting with BotFather). The bot processes supported links in any chat where it can receive messages.

You must supply an `.env` file. Clone the repository, copy `.env.example` to `.env`, and set `TELEGRAM_BOT_TOKEN` there:

```powershell
Copy-Item .env.example .env
# Edit .env and set TELEGRAM_BOT_TOKEN (and optional Bluesky credentials).
```

Keep `.env` private; it is excluded from Git. `appsettings.json` contains only non-secret application settings.

## Run the published image with Docker Compose

The repository includes `docker-compose.yml` and uses the prebuilt image published to GitHub Container Registry. Docker Compose automatically reads `.env` and passes it to the container:

```powershell
docker compose up -d
```

To update to the newest published image:

```powershell
docker compose pull
docker compose up -d
```

View or follow application logs with:

```powershell
docker compose logs --follow
```

Stop the bot with:

```powershell
docker compose down
```

## Run the published image directly

If you do not want to use Docker Compose, run the image directly while providing `.env`:

```powershell
docker run -d --name telegram-media-grabber --restart unless-stopped --env-file .env ghcr.io/vinimk/telegrammediagrabberbot:latest
```

If the package is private, authenticate before pulling:

```powershell
docker login ghcr.io
```

Docker builds are only needed for local source changes or custom images. The published image is a Linux amd64 musl Native AOT executable in an Alpine image; it does not include the .NET runtime. Alpine packages provide gallery-dl and yt-dlp in a shared Python environment, FFmpeg, and Deno. The current default download paths use yt-dlp; gallery-dl remains in the image but is not active in the standard scraper routing.

To build the image locally instead:

```powershell
docker build --target final -t telegram-media-grabber:local .
docker run -d --name telegram-media-grabber --restart unless-stopped --env-file .env telegram-media-grabber:local
```

To build and push a multi-architecture image for supported platforms, use Docker Buildx:

```powershell
docker buildx build --platform linux/amd64,linux/arm64 --target final -t your_image_name --push .
```

After that, the bot is up and running, any message that is sent to it or to a group it has access it will process it. Application logs are written as single-line UTC-stamped console output, which Docker captures for `docker logs`:

```powershell
docker logs --follow <container-name-or-id>
```

# Fast local development

For faster local iterations, build the SDK-backed local target. It runs `dotnet watch` directly against your mounted source tree: no `dotnet publish` step and no NativeAOT compilation. Rebuild the image when the Dockerfile or dependencies change; ordinary source edits are picked up by `dotnet watch`:

```powershell
docker build --target local -t telegram-media-grabber:local .
docker run --rm --env-file .env -v "${PWD}/src/TelegramMediaGrabberBot:/src/TelegramMediaGrabberBot" telegram-media-grabber:local
```

A plain `docker build` defaults to the SDK-backed local stage and skips Native AOT. Use `--target final` only when building the production image; that stage publishes the musl Native AOT executable.

# C# language version

The application targets .NET 11 and uses the stable C# 15 language version selected by the .NET 11 SDK. Scraped results are modeled as a C# 15 union of text and media content, so consumers handle the supported result shapes explicitly. Preview-only memory-safety features are not enabled.

# Docker provider integration tests

Integration tests run on the host and use `docker run` to execute the scraper mode. Set `SCRAPER_DOCKER_LOCAL=true` to use the SDK-backed local image for iteration; this skips Native AOT publish. The default mode runs the production Native AOT image for final validation. The container performs extraction, downloads every extracted media item, and uses `ffprobe` to confirm that each file contains a decodable image or video stream before returning structured JSON. The host-side tests require positive downloaded-byte counts and validated media alongside the source, media types, and Telegram-formatted caption. They do not contact Telegram.

Choose public post URLs and put them in `tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env` (start from `tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env.example`). Each non-empty provider URL is included in test discovery. Instagram supports separate post and Reels fixtures. Bluesky credentials in the env file are passed only into the Docker container. The active yt-dlp route does not use the gallery-dl cookie-file option. Build the local image for iteration, then run the integration project from Visual Studio Test Explorer or the command line:

```powershell
Copy-Item tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env.example tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env
# Edit provider-urls.env with fixture URLs and credentials.
docker build --target local -t telegram-media-grabber:local .
$env:SCRAPER_DOCKER_LOCAL = "true"
dotnet test tests/TelegramMediaGrabberBot.IntegrationTests/TelegramMediaGrabberBot.IntegrationTests.csproj
```

The tests automatically locate `tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env`; set `PROVIDER_TEST_ENV_FILE` if it is elsewhere. To use a differently tagged app image, set `SCRAPER_DOCKER_IMAGE`. A named Docker volume (`telegram-media-grabber-test-data`) is shared by scraper runs; override it with `SCRAPER_DOCKER_DATA_VOLUME`. Although the gallery-dl downloader supports an externally mounted cookie file, the normal scraper routes currently use yt-dlp and do not pass that cookie file through. The `--scrape <url>` mode prints a single JSON result and exits without starting Telegram polling. It returns a nonzero status if an extracted media item cannot be downloaded, exceeds 50 MB, or cannot be decoded by `ffprobe`; diagnostics are written to standard error.
