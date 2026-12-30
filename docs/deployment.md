# Deployment

The repository publishes a Linux container image to GitHub Container Registry. The production image is a Native AOT executable and does not contain the .NET runtime.

## Docker Compose

Create an environment file, then start the bot:

```powershell
Copy-Item .env.example .env
# Edit .env and set TELEGRAM_BOT_TOKEN.

docker compose pull
docker compose up -d
```

Useful commands:

```powershell
docker compose logs --follow
docker compose down
```

Docker Compose reads `.env` and mounts persistent data at `/app/data`.

## Docker run

```powershell
docker run -d --name telegram-media-grabber --restart unless-stopped --env-file .env ghcr.io/vinimk/telegrammediagrabberbot:latest
```

For private package access:

```powershell
docker login ghcr.io
```

## Local production image

```powershell
docker build --target final -t telegram-media-grabber:local .
docker run -d --name telegram-media-grabber --restart unless-stopped --env-file .env telegram-media-grabber:local
```

For a multi-architecture image:

```powershell
docker buildx build --platform linux/amd64,linux/arm64 --target final -t your-image-name --push .
```

Application logs use single-line UTC timestamps and are written to standard output for `docker logs`.
