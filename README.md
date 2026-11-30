# BusinessTwin

Business Twin is a web-based decision simulator that helps owners of small service businesses (starting with salons and barbershops) test a decision such as hiring a worker, changing a price or spending more on marketing before they make it. The owner enters today's monthly figures, adds changes, and compares sales, costs, monthly result, cash and staff capacity month by month in a pessimistic, expected and optimistic case.

Status: proof of concept working end to end: landing page, sign-in, salon setup, baseline dashboard, decision builder with live three-case results, outcome and comparison views. Next: usability testing.

Stack: React + TypeScript (Vite) · ASP.NET Core Web API (C#, .NET 10) · PostgreSQL · REST/JSON · EU hosting.

## Repository

```
api/                         ASP.NET Core solution (BusinessTwin.slnx)
  BusinessTwin.Api/          Endpoints, auth, validation, ownership guard, EF Core + migrations
  BusinessTwin.Engine/       Scenario engine: pure C#, no web or DB code
  BusinessTwin.Engine.Tests/ Hand-worked reference cases
  openapi/openapi.json       API contract, regenerated on every API build
web/                         React + TS SPA; src/api/schema.d.ts is generated from the contract
docker-compose.yml           Local API + PostgreSQL
docs/                        Overview, architecture, calculation model, process
```

## Running locally

Requirements: .NET 10 SDK, Node 24, and Docker (or a PostgreSQL 16+ you run yourself).

```bash
# 1. Database + API
cp .env.example .env               # set POSTGRES_PASSWORD
docker compose up --build          # API on http://localhost:5175, migrations run on start

# 2. Web app
cd web && npm install && npm run dev   # http://localhost:5173, proxies /api to the API
```

Running the API outside Docker (against any PostgreSQL):

```bash
cd api
dotnet user-secrets --project BusinessTwin.Api set ConnectionStrings:Default \
  "Host=localhost;Port=5432;Database=businesstwin;Username=businesstwin;Password=<your password>"
dotnet run --project BusinessTwin.Api        # http://localhost:5175, OpenAPI at /openapi/v1.json
```

## Hosting

Free test hosting: web app on Vercel, API on Render (Frankfurt), PostgreSQL on Neon (Frankfurt). Config in `web/vercel.json` and `render.yaml`; step-by-step guide in [`docs/deployment.md`](docs/deployment.md).

## Everyday commands

| Task | Command |
|---|---|
| Engine and API tests | `cd api && dotnet test` (API tests use in-memory SQLite; no database server needed) |
| New migration | `cd api && dotnet tool restore && dotnet ef migrations add <Name> -p BusinessTwin.Api -o Data/Migrations` |
| Refresh API types in the web app | `cd api && dotnet build`, then `cd web && npm run gen:api` |
| Web build / lint | `cd web && npm run build && npm run lint` |

CI (`.github/workflows/ci.yml`) builds both apps, runs the engine and API tests, and fails if the OpenAPI document or the generated TypeScript types are out of date.

See [`docs/`](docs/) for the project overview, architecture, calculation model and process, and [`CLAUDE.md`](CLAUDE.md) for the context Claude Code uses in this repo.
