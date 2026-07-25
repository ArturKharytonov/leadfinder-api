# LeadFinder API

ASP.NET Core Web API that scrapes conveyancing solicitor listings from solicitors.com for user-selected locations, stores run history in an in-memory database, and returns a report-ready response.

## Tech

- .NET 10 Web API
- EF Core InMemory provider
- Custom scraper/parser (no third-party scraping library)

## Clean Architecture Structure

- `LeadFinder.Api`: presentation layer (controllers, request/response contracts, composition root)
- `LeadFinder.Application`: use-cases and orchestration (`SearchRunService`, abstractions/interfaces)
- `LeadFinder.Domain`: core domain models and constants
- `LeadFinder.Infrastructure`: external integration logic (web scraping implementation + parser)
- `LeadFinder.Persistence`: data access and repository implementation (EF Core InMemory)
- `LeadFinder.Api.Tests`: unit tests



## Features

- Queue-first async pipeline: API enqueues runs, background worker processes them.
- Run each location scrape in parallel with bounded concurrency.
- Scrape solicitor listing details (name, location, phone/email/website, rating, review count, profile URL where available).
- Track per-run and per-location status (`Pending`, `Running`, `Completed`, `Failed`).
- Save each run and expose report insights once results are available:
  - totals per location
  - contact coverage percentage
  - top-rated solicitors
  - "new solicitors since previous run"
- Return history of recent runs.



## API Endpoints

- `GET /api/config/default-locations`
- `POST /api/search-runs`
- `GET /api/search-runs?take=10`
- `GET /api/search-runs/{runId}`



### Example Request

`POST /api/search-runs`

```json
{
  "locations": ["London", "Manchester", "Leeds"]
}
```

Example response (accepted):

```json
{
  "runId": "0f4f866f-0e39-4467-b5af-a6ef41784ea4",
  "status": "Pending",
  "createdAtUtc": "2026-07-23T17:00:00Z"
}
```

Then poll:

- `GET /api/search-runs/{runId}` for run progress and final result payload



## Run Locally

1. From `leadfinder-api`:
  - `dotnet restore LeadFinder.slnx`
  - `dotnet test LeadFinder.slnx -c Release`
  - `dotnet run --project LeadFinder.Api`
2. API starts on launch profile ports (default):
  - `https://localhost:7218`
  - `http://localhost:5029`



## Full Local Runbook (API + Web)

1. Start backend:
  - from `leadfinder-api`: `dotnet run --project LeadFinder.Api`
2. Start frontend:
  - from `leadfinder-web`: `npm install`
  - `npm start`
3. Open web app:
  - `http://localhost:3000` (or `http://localhost:3001` if 3000 is busy)
4. Verify API URL in frontend env:
  - `leadfinder-web/.env` should contain `REACT_APP_API_BASE_URL=https://localhost:7218`



## Notes

- Storage is in-memory by design for this task (history resets when API restarts).
- Scraper resolves location pages via `/{location}-solicitors.html` and parses `result-item` blocks.



## Scaling Roadmap (When Load Grows)

When traffic and scrape volume increase, the recommended evolution path is:

- Add `RabbitMQ`:
  - move internal in-process queue to broker-based messaging
  - API publishes `SearchRunRequested`
  - worker services consume scrape jobs independently
  - add retry/backoff + dead-letter queues
- Add `Redis`:
  - replace in-memory cache with distributed cache for multi-instance deployments
  - keep location-report cache shared across all service instances
- Add `SignalR` instead of polling:
  - push run status/progress updates to clients in real time
  - remove frequent `GET /api/search-runs/{runId}` polling

