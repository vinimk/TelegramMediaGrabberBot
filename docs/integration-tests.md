# Provider integration tests

The integration project runs the application in Docker and validates downloaded media with `ffprobe`. It does not contact Telegram.

## Setup

```powershell
Copy-Item tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env.example tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env
# Add public provider URLs and optional provider credentials.

docker build --target local -t telegram-media-grabber:local .
$env:SCRAPER_DOCKER_LOCAL = "true"
dotnet test tests/TelegramMediaGrabberBot.IntegrationTests/TelegramMediaGrabberBot.IntegrationTests.csproj
```

The default test mode uses the production Native AOT image. Set `SCRAPER_DOCKER_LOCAL=true` to iterate with the SDK-backed local image.

Provider fixtures are discovered from `tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env`. The environment file can be overridden with `PROVIDER_TEST_ENV_FILE`.

## Environment overrides

- `SCRAPER_DOCKER_LOCAL`: use the SDK-backed local image.
- `SCRAPER_DOCKER_IMAGE`: select a differently tagged application image.
- `SCRAPER_DOCKER_DATA_VOLUME`: select the named Docker volume used by test scraper runs.

The tests require positive downloaded byte counts and validated media streams, in addition to source, media type, and Telegram-formatted caption data.
