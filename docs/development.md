# Local development

## NativeAOT-free local container

The `local` Docker target runs `dotnet watch` against the mounted source tree. Rebuild the image only when the Dockerfile or dependencies change.

```powershell
docker build --target local -t telegram-media-grabber:local .
docker run --rm --env-file .env -v "${PWD}/src/TelegramMediaGrabberBot:/src/TelegramMediaGrabberBot" telegram-media-grabber:local
```

A normal `docker build` defaults to this SDK-backed stage. Use `--target final` for the production Native AOT image.

## Solution files

Use `TelegramMediaGrabberBot.slnx`, which includes both the application and integration-test projects. Visual Studio and `dotnet` support the solution file format through the current .NET SDK.

## Configuration

Copy `.env.example` to `.env` and keep secrets out of source control. `appsettings.json` contains non-secret settings.

## Scrape command

```powershell
docker build --target final -t telegram-media-grabber:local .
docker run --rm --env-file .env telegram-media-grabber:local --scrape "https://example.com/post"
```

The command prints one JSON result and exits without starting Telegram polling.
