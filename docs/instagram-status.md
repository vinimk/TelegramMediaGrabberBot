# Instagram downloader status

**Latest status (2026-12-29): both configured Instagram integration fixtures passed using the restored yt-dlp paths.**

The gallery-dl trial had returned `401 Unauthorized` for these fixtures, so normal scraper routing has been switched back to yt-dlp. The carousel and Reel fixture tests now pass in the local Docker integration run. This confirms those specific URLs worked at test time; it does not guarantee all Instagram posts or videos will work. Other provider tests are independent and should be assessed separately.

## Downloader state

The gallery-dl implementation remains in the codebase and Docker image for future evaluation, but the normal scraper routes currently do not call it. Its optional Netscape cookie-file support is therefore not used by the active Instagram download path. The app does not perform an Instagram login or refresh cookies automatically.

If a future change re-enables gallery-dl, its cookie path can be configured through `INSTAGRAM_COOKIE_FILE` and the file should be mounted read-only. Treat any session cookie file like a password and never commit or publish it; Instagram can invalidate cookies before their listed expiration.

See the [README deployment and integration-test instructions](../README.md) for current behavior.

## Integration-test expectations

- The configured carousel and Reel fixtures passed with yt-dlp in the latest targeted run.
- The current scraper route does not pass Instagram cookies to gallery-dl; no cookie file was used for that successful test run.
- Instagram access can vary by URL, account, and provider-side restrictions; rerun the relevant fixture if the behavior changes.
- Other provider tests are independent; their results should be assessed separately.
