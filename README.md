# TelegramMediaGrabberBot
This bot once added will download tweets, medias(video/images) from various websites (including instagram, tiktok, youtube shorts, etc) and send to your group/chat, this removes the necessity of the users to leave the chat to another app to see this kind of content, this also fixes that a lot of websites have the preview broken, since the media will be sent fully. 
This project is only configured to work with docker, because of the dependencies on yt-dlp and ffmpeg, in theory it could be done without the docker image, but since the deploy is way easier and the developement inside the container works great with visual studio 2022, this is the way it is done.

# Usage and deploy
First, clone the repository in the machine you wanna deploy, create a new telegram bot with @BotFather on telegram, get the token and make sure your bot is allowed to see the messages in the group (privacy setting that has to be set with BotFather), after that, copy the token for the bot and put inside the appsettings.json in the correct place.
After that, you can configure the WhiteListed chats, or not, if you leave it null/empty, it will work for any person that interacts with it/any group that has the bot, to configure it:
Get the id from the group/the user, the easiest way is using @myidbot, add it to the groups/send it a private message, get the id with the command /getid or /getgroupid, copy the ID and put it into the array in the appsettings.json, separete it with commas, save the file and you are good to go.
The bot will work by default with the domains in the SupportedWebSites tag, but any website that is supported by yt-dlp should work because the implementation is generic, so if you have any website that is supported by yt-dlp, just add it to the appsettings.json and it should work.
Your machine should have docker and docker-compose working, go to the directory that the cloned repo is, then you just run the commands:
Of course the any_name can be change to any name that you want
```
docker build -t any_name .
```
The image will be built for the Docker host architecture (Linux x64 or arm64), with the .NET application published as a musl Native AOT executable. The final image uses Alpine and does not include the .NET runtime; the standalone executable only needs native system libraries. Alpine packages provide yt-dlp's Python environment, FFmpeg, 7-Zip, and Deno. Then simply run it:
```
docker run -d any_name
```

To build and push a multi-architecture image for both supported platforms, use Docker Buildx:
```
docker buildx build --platform linux/amd64,linux/arm64 -t your_image_name --push .
```

After that, the bot is up and running, any message that is sent to it or to a group it has access it will process it.

# Fast local development

For faster local iterations, build the SDK-backed local target. It runs `dotnet watch` directly against your mounted source tree: no `dotnet publish` step and no NativeAOT compilation. Rebuild the image when the Dockerfile or dependencies change; ordinary source edits are picked up by `dotnet watch`:

```powershell
docker build --target local -t telegram-media-grabber:local .
docker run --rm -v "${PWD}:/src" -w /src telegram-media-grabber:local
```

The default Docker build and the Buildx deployment command above continue to produce the NativeAOT image for live deployment.

# Docker provider integration tests

Integration tests run on the host and use `docker run` to execute the production Native AOT image's scraper mode. The container performs extraction, downloads every extracted media item, and uses `ffprobe` to confirm that each file contains a decodable image or video stream before returning structured JSON. The host-side tests require positive downloaded-byte counts and validated media alongside the source, media types, and Telegram-formatted caption. They do not contact Telegram. Gfycat is explicitly skipped because the service has shut down.

Choose public post URLs and put them in `IntegrationTests/provider-urls.env` (start from `IntegrationTests/provider-urls.env.example`). Each non-empty provider URL is included in test discovery. Instagram supports separate post and Reels fixtures. Credentials in the env file are passed only into the Docker container. Build the production image, then run the integration project from Visual Studio Test Explorer or the command line:

```powershell
Copy-Item IntegrationTests/provider-urls.env.example IntegrationTests/provider-urls.env
# Edit provider-urls.env with fixture URLs and credentials.
docker build -t telegram-media-grabber-test:local .
dotnet test IntegrationTests/TelegramMediaGrabberBot.IntegrationTests.csproj
```

The tests automatically locate `IntegrationTests/provider-urls.env`; set `PROVIDER_TEST_ENV_FILE` if it is elsewhere. To use a differently tagged app image, set `SCRAPER_DOCKER_IMAGE`. The `--scrape <url>` mode prints a single JSON result and exits without starting Telegram polling. It returns a nonzero status if an extracted media item cannot be downloaded, exceeds 50 MB, or cannot be decoded by `ffprobe`; diagnostics are written to standard error.
