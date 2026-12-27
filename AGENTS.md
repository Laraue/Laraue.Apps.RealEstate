# AGENTS.md

Conventions and gotchas for AI agents in this repo that aren't obvious from the code.

## What this project is

Collects flats for sale in Tbilisi from tbilisi-rent.ge and home.ss.ge, grades their renovation from the photos with a local model, and
serves them through an API to the separate frontend (`laraue-apartments`) and to a Telegram bot.

Flow: crawler saves a flat → `WorkerHost` grades it and sets `PredictedAt` and `ReadyAt` → API and bot show it.

## Project layout

Solution: `Laraue.Apps.RealEstate.sln`. Projects are named `Laraue.Apps.RealEstate.<name>`.

- `DataAccess` - EF Core `AdvertisementsDbContext`, entities, migrations. `Contracts` - DTOs and enums.
- `AppServices` - reading flats: filters, search, price comparison. `ApiHost` - REST host over it.
- `Crawling.Contracts`, `Crawling.AppServices` (`TbilisiRent/`, `SsGe/`), `CrawlingHost` - the crawlers.
- `Prediction.AppServices` (model, photo resize, flat rating).
- `WorkerHost` - grades new flats, removes unavailable listings and ones without photos.
- `Telegram.AppServices` (screens, texts, site links), `TelegramHost` (routes, users) - the bot. It shows the best flats
  for rooms and a budget and links to the site. `SiteLinks` repeats `layers/listings/shared/urls.ts` of
  `laraue-apartments`: change both together. A new text goes to `BotTexts` in all three languages. Its job
  `NotifyAboutNewFlatsJob` sends new flats once a day; it lives in `TelegramHost`, the only host with the bot token. The
  name, descriptions and commands of the bot are set from `BotProfileTexts` at start (`BotProfile:Apply`), don't edit
  them in @BotFather.

**One crawling host for all crawlers**: a new source is a new job in `CrawlingHost`, turned on by `Crawlers:<Name>:Enabled`
in its section (a disabled crawler isn't registered and its options aren't checked). `SsGe` is on; its site
answers the server with a Cloudflare challenge, so production needs the Evomi proxy (`EVOMI_*` in the infra `.env`). Other background jobs go to `WorkerHost`.

## Workflow

- Tasks live in Boards, space `APR`. Post the plan as a comment on the issue and wait for a go-ahead before coding.
- Build step by step from the data model up (entities/migration, services, hosts, tests), stopping after each step for
  review instead of one big diff.
- Branch per task: `feature/<task-number>-<description>`, e.g. `feature/APR-5-recognition-deploy`.
- Commit and push only when asked.

## Deploy

- **A merge into `main` deploys `ApiHost`, `WorkerHost`, `CrawlingHost` and `TelegramHost` to production** with one workflow,
  `.github/workflows/dotnet.yml`: it builds and tests once, then every host waits for approval in its own GitHub
  environment. The image builds on the server run one at a time, it is small. A new host is a new matrix entry, an
  artifact and a GitHub environment with a required reviewer: without the environment it is deployed with no approval.
- Runtime settings such as GC mode and memory limits are set in the infra repo (`Laraue.Apps.Infra`), not in projects.
- CI builds the host and skips tests marked `[IntegrationTest]`. A green check doesn't mean the other hosts were
  tested: run `dotnet test` locally.
- Don't SSH to the server: read logs and metrics in Grafana/Loki/Prometheus, the owner runs server commands. Show any
  production script or query, read-only ones too, and wait for a yes.

## Code

- **Thin controllers**: parse the request, call a service, shape the response.
- Core logic shared by hosts doesn't live in one host.
- Use `ILogger<T>`, never bare `ILogger`.
- EF Core by default, LinqToDB only where EF can't translate a query or translates it badly.
- Project straight into the response DTO; don't `Include` a graph to read a few fields.
- A collection sized by user data is paginated (`IPaginatedRequest`, `ShortPaginateEFAsync`).
- A public method returns a named type, not a tuple. `CancellationToken` is the last parameter.
- Never write `= null!` in new code (`House.Street` and `Street.City` are older exceptions): a reference navigation is
  nullable, a collection is `= []`.
- Option defaults live in the host's `appsettings.json`, not in the class: no initializers, properties are `required`.
  A missing setting becomes zero or null, so add every new one to `appsettings.json` and to the options' `Validate`
  check, which stops the host at start.
- Secrets come from the environment or gitignored settings. Never print or commit them.
- Many `.cs` files start with a UTF-8 BOM and use CRLF: keep what a file has when editing it.

## Background jobs

- **An exception that leaves a job stops the whole host.** Catch expected failures (network, a changed page) and wait.
- Job state is saved through a separate scope.

## Crawling and photos

- One request at a time, with the configured delay, as `flat-crawler/1.0`. Don't speed it up or put personal details in
  the user agent.
- Never read or store seller names and phones. Phones are masked in descriptions.
- A test page in `tests/.../html` must hold made-up data only: the repository is public.
- tbilisi-rent.ge: find flats in `sitemap.xml` (the list feed `/webapp/` is disallowed by its robots.txt), read
  `/details?id=N`; the data is the `preload-data` JSON. It answers 429 to more than about one request per 9 seconds, keep
  `RequestDelay` at 10 s. Prices have no currency, USD is assumed.
- ss.ge data is in the `__NEXT_DATA__` JSON. Over its request limit the site answers 200 with `"rateLimited": true` and no
  data: it is a refusal (`blocked`), not a changed page. Coordinates are often missing, and house number `"0"` means none.

## Grading

- The model file (`models/renovation.onnx`, 88 MB) is not in git. Training scripts and labels live outside the repo.
- `PillowResize` repeats Pillow's bilinear resize used in training. Don't replace it with another resize: grades change.
- Flats the seller lists as unfinished (a frame, under renovation or construction) get no grade, because their photos
  are often renderings (`FlatRating.IsUnfinished`).
- A changed listing resets `PredictedAt` and `ReadyAt`, so it is hidden until graded again.

## Database safety

- Migrations apply on startup in the hosts and in tests.
- Never edit a migration that was applied anywhere: add a new one.
- **Never run `dotnet ef database drop`** - `--startup-project` decides the connection string. Before any destructive
  operation confirm which database it targets, and ask if unsure.

## Tests

- Integration tests need PostgreSQL. They **delete the data** of the database they use: `test_real_estate` by default, or
  the connection string in `REAL_ESTATE_TEST_DB`. Never point it at a database with real data.
- Test through the public API: no `InternalsVisibleTo`. A knob a test needs is a real option or a constructor parameter.
- Naming: `{Handler}_Should{ExpectedBehavior}_When{Condition}`, one case per `[Fact]`/`[Theory]`. Assert on observable
  behaviour, not on logs.

## Build-lock protocol

`MSB3026`/`MSB3027` file-lock errors mean a host is running and holding the DLLs. Don't kill it - ask the user to stop
it, then retry.
