# TelegramMediaGrabberBot
This bot once added will download posts, medias(video/images) from various websites (including instagram, tiktok, youtube shorts, etc) and send to your group/chat, this removes the necessity of the users to leave the chat to another app to see this kind of content, this also fixes that a lot of websites have the preview broken, since the media will be sent fully.
This project is configured to run in Docker, which provides yt-dlp and FFmpeg. The current default download paths use the existing yt-dlp implementation; gallery-dl remains in the codebase and image but is not currently used by the normal scraper routes.

# Usage and deploy
First, clone the repository on the machine you want to deploy, create a Telegram bot with @BotFather, and make sure it is allowed to see group messages (configure the bot's privacy setting with BotFather). Copy `.env.example` to `.env` and set `TELEGRAM_BOT_TOKEN` there. Optional Bluesky credentials can also be set in `.env`; keep this file private because it is excluded from Git. `appsettings.json` contains only non-secret application settings. The bot processes supported links in any chat where it can receive messages.
The bot uses its existing provider-specific extractors and yt-dlp download paths. gallery-dl was added for evaluation, but it is not active in the standard scraper routing. The latest targeted integration run passed both configured Instagram fixtures (carousel and Reel) with yt-dlp; this confirms those fixtures worked at test time, but does not guarantee all Instagram posts or videos will work.
Your machine should have docker and docker-compose working, go to the directory that the cloned repo is, then you just run the commands:
Of course the any_name can be change to any name that you want
```
docker build --target final -t any_name .
```
The image will be built for the Docker host architecture (Linux x64 or arm64), with the .NET application published as a musl Native AOT executable. The final image uses Alpine and does not include the .NET runtime; the standalone executable only needs native system libraries. Alpine packages provide gallery-dl and yt-dlp in a shared Python environment, FFmpeg, 7-Zip, and Deno. Then run it:
```
docker run -d any_name
```

To build and push a multi-architecture image for both supported platforms, use Docker Buildx:
```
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
docker run --rm -v "${PWD}:/src" -w /src telegram-media-grabber:local
```

A plain `docker build` defaults to the SDK-backed local stage and skips Native AOT. Use `--target final` only when building the production image; that stage publishes the musl Native AOT executable.

# C# language version

The application targets .NET 11 and uses the stable C# 15 language version selected by the .NET 11 SDK. Scraped results are modeled as a C# 15 union of text and media content, so consumers handle the supported result shapes explicitly. Preview-only memory-safety features are not enabled.

# Docker provider integration tests

Integration tests run on the host and use `docker run` to execute the scraper mode. Set `SCRAPER_DOCKER_LOCAL=true` to use the SDK-backed local image for iteration; this skips Native AOT publish. The default mode runs the production Native AOT image for final validation. The container performs extraction, downloads every extracted media item, and uses `ffprobe` to confirm that each file contains a decodable image or video stream before returning structured JSON. The host-side tests require positive downloaded-byte counts and validated media alongside the source, media types, and Telegram-formatted caption. They do not contact Telegram.

Choose public post URLs and put them in `IntegrationTests/provider-urls.env` (start from `IntegrationTests/provider-urls.env.example`). Each non-empty provider URL is included in test discovery. Instagram supports separate post and Reels fixtures. Bluesky credentials in the env file are passed only into the Docker container. The active yt-dlp route does not use the gallery-dl cookie-file option. Build the local image for iteration, then run the integration project from Visual Studio Test Explorer or the command line:

```powershell
Copy-Item IntegrationTests/provider-urls.env.example IntegrationTests/provider-urls.env
# Edit provider-urls.env with fixture URLs and credentials.
docker build --target local -t telegram-media-grabber:local .
$env:SCRAPER_DOCKER_LOCAL = "true"
dotnet test IntegrationTests/TelegramMediaGrabberBot.IntegrationTests.csproj
```

The tests automatically locate `IntegrationTests/provider-urls.env`; set `PROVIDER_TEST_ENV_FILE` if it is elsewhere. To use a differently tagged app image, set `SCRAPER_DOCKER_IMAGE`. A named Docker volume (`telegram-media-grabber-test-data`) is shared by scraper runs; override it with `SCRAPER_DOCKER_DATA_VOLUME`. Although the gallery-dl downloader supports an externally mounted cookie file, the normal scraper routes currently use yt-dlp and do not pass that cookie file through. The `--scrape <url>` mode prints a single JSON result and exits without starting Telegram polling. It returns a nonzero status if an extracted media item cannot be downloaded, exceeds 50 MB, or cannot be decoded by `ffprobe`; diagnostics are written to standard error.
