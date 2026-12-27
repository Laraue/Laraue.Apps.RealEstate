# Laraue.Apps.RealEstate

Collects flats for sale in Tbilisi from [ss.ge](https://home.ss.ge), grades their renovation from the photos with a local
model and serves them through an API. The web frontend is
[laraue-apartments](https://github.com/Laraue/laraue-apartments).

## How it works

1. `CrawlingHost` reads new and changed listings.
2. `WorkerHost` grades the photos of each flat from 1 (rough finish) to 6 (design project) and makes the flat
   visible. Flats the seller lists as unfinished stay without a grade.
3. `ApiHost` returns flats with search, district, metro, room, price and grade filters, and compares each price with
   similar flats.

## Hosts

All project names start with `Laraue.Apps.RealEstate.`.

| Host | Purpose |
|---|---|
| `ApiHost` | REST API |
| `CrawlingHost` | The ss.ge crawler; every crawler gets its own host |
| `WorkerHost` | Photo grading, removes unavailable listings and ones without photos |
| `TelegramHost` | Telegram bot: finds the best flats for rooms and a budget, links to the site |

## Local run

Requirements:

- .NET 11 SDK.
- PostgreSQL 15 or newer. Hosts use `localhost:5432`, database `real_estate`, user and password `postgres`; override with
  `ConnectionStrings__Postgre`. Migrations apply on start.
- The model file for `WorkerHost`, `renovation.onnx` (88 MB, ONNX). It isn't in the repository. Set its location
  with `Recognition__ModelPath`. It runs on CPU.

```bash
dotnet run --project src/Laraue.Apps.RealEstate.CrawlingHost
```

```bash
Recognition__ModelPath=/path/to/renovation.onnx dotnet run --project src/Laraue.Apps.RealEstate.WorkerHost
```

```bash
dotnet run --project src/Laraue.Apps.RealEstate.ApiHost
```

`TelegramHost` needs `Telegram__Token`. It sends new flats once a day, from `Notifications__SendAt` (Tbilisi time).

### How an ss.ge session ends

The list is read with `order=1` (date descending), so it is sorted by the time a flat was published or moved up,
newest first, and paid ads do not come first. A session reads pages until it meets a page whose flats were all
ordered before the start of the previous session minus `SessionOverlap` (30 minutes). Everything after that page
was seen already. The first session has no previous one and reads up to `MaxPagesPerSession` (100).
A session that reaches the page limit before the previous session logs a warning: the flats on later pages are
missed.

There is no full pass over the whole list (more than 6,000 pages for Tbilisi). A seller who changes a price without
moving the ad up is not seen again until the ad is moved up.

### Evomi Core Residential for ss.ge

Set `Crawlers__SsGe__Enabled=true` and `Crawlers__SsGe__Evomi__Enabled=true` in the
crawler host to route ss.ge listing and detail requests through Evomi over HTTPS.
Set `Crawlers__SsGe__Evomi__Username` and `Crawlers__SsGe__Evomi__Password` through
the host's secret configuration. Use the base proxy password from Evomi. The
crawler appends the country from `Crawlers__SsGe__Evomi__Country`, which defaults to
`GE`. Override the HTTPS gateway with `Crawlers__SsGe__Evomi__Endpoint` if needed.
See [Evomi country settings](https://docs.evomi.com/proxy-instructions/residential-proxies/geo-targetting/country/).

Photo downloads in WorkerHost and tbilisi-rent.ge requests use their own clients.
The proxy is off by default, and the existing crawler delay and backoff apply when enabled.
Every request through the proxy opens a new connection, so that the proxy can give it another IP.

Evomi bills by traffic, so the crawler counts it on the wire (encrypted and compressed, with headers,
as the proxy bills it) and limits one request:

- Metric `crawler_proxy_traffic_bytes_total{source="ss.ge", direction="sent|received"}` is the total
  traffic of the proxy connections. A page takes about 50 KB, although the decoded HTML is several times bigger.
- `Crawlers__SsGe__Evomi__MaxResponseBytes` (default 204800, 200 KB) is the most traffic one request may take.
  A request over the limit is dropped while it is read, counted in
  `crawler_page_failures_total{reason="too_large"}` and tried again after `PauseWhenUnreachable`.

## Tests

```bash
dotnet test
```

Integration tests need PostgreSQL and delete the data of the database they use: `test_real_estate` by default, or the
connection string in `REAL_ESTATE_TEST_DB`.
