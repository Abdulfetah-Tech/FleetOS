# EthioFleet

EthioFleet is a multi-tenant fleet-management platform for businesses. This monorepo uses a Clean Architecture .NET backend and an Angular frontend.

## Repository structure

```text
EthioFleet/
├── backend/
│   ├── EthioFleet.Api/
│   ├── EthioFleet.Application/
│   ├── EthioFleet.Domain/
│   ├── EthioFleet.Infrastructure/
│   └── EthioFleet.Tests/
├── frontend/
│   └── ethiofleet/
├── docs/
├── .github/workflows/
├── EthioFleet.slnx
└── docker-compose.yml
```

The solution remains at the repository root. References point inward: API -> Application/Infrastructure, Infrastructure -> Application/Domain, Application -> Domain, Domain -> no project dependencies.

## Prerequisites

- .NET 10 SDK
- Node.js 24 and npm compatible with the frontend lockfile
- Docker Desktop with Compose for PostgreSQL, Redis, and container-backed integration tests

## Local setup with Docker Compose

1. Copy `.env.example` to `.env`, then replace the PostgreSQL password and JWT signing key with unique local values. `.env` is git-ignored; never put production secrets in it or commit it.
2. Start PostgreSQL, Redis, and the API from the repository root:

   ```powershell
   docker compose up --pull always -d api postgres redis
   docker compose ps
   ```

   The API is available at `http://localhost:5062`. Check readiness at `http://localhost:5062/health/ready`. If PostgreSQL's default host port is already occupied, set `POSTGRES_PORT=5434` in `.env` before starting Compose.
3. Install and run Angular in a separate terminal:

   ```powershell
   npm ci --prefix .\frontend\ethiofleet
   npm start --prefix .\frontend\ethiofleet
   ```

   Open `http://localhost:4200`. The frontend reads its API origin from `frontend/ethiofleet/public/runtime-config.js`; the default is `http://localhost:5062/api/v1`.
4. Stop the Compose services when finished:

   ```powershell
   docker compose down
   ```

   This preserves the PostgreSQL volume. To delete local database data as well, use `docker compose down --volumes` deliberately.

ASP.NET Core does not load `.env` files when running the API directly on the host. For that workflow, store the database connection string, Redis connection string, and JWT signing key in User Secrets. Point the database connection string at the published PostgreSQL host port, then run the API project.

Account registration, confirmation resend, and password-reset requests require an email sender. Configure SMTP through environment variables or User Secrets; email-dependent endpoints return `503 Service Unavailable` when no sender is configured.

## Build, migrations, and tests

```powershell
dotnet tool restore
dotnet restore .\EthioFleet.slnx
dotnet build .\EthioFleet.slnx --configuration Release
dotnet test .\backend\EthioFleet.Tests\EthioFleet.Tests.csproj --configuration Release
```

PostgreSQL integration tests use Testcontainers and require Docker. EF Core migrations are maintained in `backend/EthioFleet.Infrastructure/Persistence/Migrations`; apply pending migrations to the configured database with:

```powershell
dotnet tool run dotnet-ef database update --project .\backend\EthioFleet.Infrastructure\EthioFleet.Infrastructure.csproj --startup-project .\backend\EthioFleet.Api\EthioFleet.Api.csproj
```

## API endpoints

- `GET /health/live` — process liveness.
- `GET /health/ready` — readiness, including PostgreSQL and Redis connectivity.
- `/api/v1` — API version metadata.
- `/api/v1/*` — authenticated fleet, driver, trip, fuel, maintenance, inspection, incident, notification, organization, and report endpoints.
- `/scalar/v1` and `/openapi/v1.json` — development-only API documentation.

See [API_DOCUMENTATION.md](./API_DOCUMENTATION.md) for the current endpoint inventory. See [PROJECT_AUDIT.md](./PROJECT_AUDIT.md), [SYSTEM_ARCHITECTURE.md](./SYSTEM_ARCHITECTURE.md), [DATABASE_DESIGN.md](./DATABASE_DESIGN.md), [IMPLEMENTATION_ROADMAP.md](./IMPLEMENTATION_ROADMAP.md), and [DEVELOPMENT_PROGRESS.md](./DEVELOPMENT_PROGRESS.md) for the verified baseline and delivery plan. Existing design records remain in `docs/`.
