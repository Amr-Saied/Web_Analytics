# Web Analytics Data Aggregator

A .NET 8 backend system that aggregates Google Analytics (GA) and PageSpeed Insights (PSI) data through a RabbitMQ message broker, processes it with a background worker, and exposes reporting APIs with JWT authentication.

## Architecture Diagram

**Flow: Producer → Broker → Consumer → DB → API**

```
┌─────────────┐     ┌─────────────┐
│ GA JSON     │     │ PSI JSON    │
│ Files       │     │ Files       │
└──────┬──────┘     └──────┬──────┘
       │                   │
       └─────────┬─────────┘
                 │
                 ▼
       ┌─────────────────────┐
       │  Adapters           │  (Parse JSON)
       │  - GA Adapter       │
       │  - PSI Adapter      │
       └──────────┬──────────┘
                  │
                  ▼
       ┌─────────────────────┐
       │  Combiner           │  (Merge GA + PSI)
       └──────────┬──────────┘
                  │
                  ▼
┌─────────────────────────────────────────┐
│         PRODUCER (API Service)           │
│  POST /api/analytics/ingest              │
└──────────────────┬───────────────────────┘
                   │
                   ▼
┌─────────────────────────────────────────┐
│         BROKER (RabbitMQ)                │
│  Exchange: analytics.raw                 │
│  Queue: analytics.raw.q                  │
│  DLQ: analytics.dlq                      │
└──────────────────┬───────────────────────┘
                   │
                   ▼
┌─────────────────────────────────────────┐
│         CONSUMER (Worker Service)       │
│  - Consumes messages                    │
│  - Retry logic (3 attempts)             │
│  - Dead Letter Queue (DLQ)              │
└──────────────────┬───────────────────────┘
                   │
                   ▼
┌─────────────────────────────────────────┐
│         DB (SQL Server)                 │
│  - RawData table                        │
│  - DailyStats (aggregated)              │
└──────────────────┬───────────────────────┘
                   │
                   ▼
┌─────────────────────────────────────────┐
│         API (Reporting Endpoints)       │
│  GET /api/reports/overview              │
│  GET /api/reports/pages                 │
│  GET /api/metrics                       │
└──────────────────┬───────────────────────┘
                   │
                   ▼
       ┌─────────────────────┐
       │  Angular Frontend   │
       │  (Dashboard UI)     │
       └─────────────────────┘
```

## Prerequisites

- **Docker Desktop** (or Docker Engine + Docker Compose)
- Optional (for local development):
  - .NET 8 SDK
  - Node.js 20+ and npm

## Quick Start

### 1. Start All Services

```bash
docker compose up -d
```

This command will start:
- SQL Server (database)
- RabbitMQ (message broker)
- API service (producer)
- Worker service (consumer)
- Angular frontend

**Wait time**: Services typically take ~60 seconds to become healthy. You can verify with:

```bash
docker compose ps
```

All services should show "healthy" status.

### 2. Access Services

Once all services are running, access:

- **API Swagger**: http://localhost:5000/swagger
- **Frontend**: http://localhost:4200
- **RabbitMQ Management UI**: http://localhost:15672 (username: `guest`, password: `guest`)
- **SQL Server**: `localhost:1433` (username: `sa`, password: `YourStrong!Passw0rd`)

## Seeding Data (How to Seed/Read JSON)

### Using the PowerShell Script

The project includes mock JSON files in the `seed/` directory:

```
seed/
├── ga/
│   ├── home.json
│   ├── about.json
│   ├── contact.json
│   └── products.json
└── psi/
    ├── home.json
    ├── about.json
    ├── contact.json
    └── products.json
```

**To seed data:**

1. Ensure the API is running (from `docker compose up -d`)

2. Run the PowerShell script from the project root:

```powershell
.\seed\seed.ps1
```

The script will:
- Read GA and PSI JSON files from `seed/ga/` and `seed/psi/`
- Match entries by date and page
- Send combined data to the API ingest endpoint
- The API will parse JSON using adapters, combine the data, and publish to RabbitMQ

3. **Verify data flow:**
   - Check RabbitMQ UI: http://localhost:15672 → Queues → `analytics.raw.q` (should show messages)
   - Check API logs: `docker compose logs -f api`
   - Check Worker logs: `docker compose logs -f worker`

### Manual API Calls

Alternatively, you can manually send data to the ingest endpoint:

```bash
curl -X POST http://localhost:5000/api/analytics/ingest \
  -H "Content-Type: application/json" \
  -d '{
    "gaDataJson": "{\"date\":\"2025-10-20\",\"page\":\"/home\",\"users\":120,\"sessions\":150,\"views\":310}",
    "psiDataJson": "{\"date\":\"2025-10-20\",\"page\":\"/home\",\"performanceScore\":0.9,\"LCP_ms\":2100}"
  }'
```

**Data Flow:**
1. JSON files → API receives data
2. **Adapters** parse GA and PSI JSON into DTOs
3. **Combiner** merges GA + PSI data into a single record
4. **Publisher** sends combined data to RabbitMQ queue (`analytics.raw.q`)
5. **Worker Consumer** processes messages, saves to database, and aggregates daily stats

## Authentication & Swagger (How to Hit Swagger + Get a JWT)

### Step 1: Access Swagger

Open http://localhost:5000/swagger in your browser.

### Step 2: Register a User

1. Find the **POST `/api/auth/register`** endpoint in Swagger
2. Click "Try it out"
3. Use this example request body:

```json
{
  "name": "Test User",
  "email": "user@example.com",
  "password": "password123"
}
```

4. Click "Execute"
5. You should receive a response with a JWT token and expiration time

### Step 3: Login to Get JWT

1. Find the **POST `/api/auth/login`** endpoint in Swagger
2. Click "Try it out"
3. Use this request body (same email/password from registration):

```json
{
  "email": "user@example.com",
  "password": "password123"
}
```

4. Click "Execute"
5. **Copy the `token` value** from the response:

```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAt": "2025-11-02T12:00:00Z"
}
```

### Step 4: Authorize in Swagger

1. Click the **"Authorize"** button (top right of Swagger UI, 🔒 icon)
2. In the "Value" field, paste your JWT token (you can include `Bearer ` prefix or just the token)
3. Click "Authorize"
4. Click "Close"

### Step 5: Test Protected Endpoints

Now you can test JWT-protected endpoints:

- **GET `/api/reports/overview`** - Total statistics across all pages
- **GET `/api/reports/pages`** - Per-page aggregated statistics
- **GET `/api/metrics`** - Prometheus metrics summary

Click "Try it out" and "Execute" on any of these endpoints. They should now work with your JWT token automatically included in the request.

## Services & Ports

| Service | URL | Credentials |
|---------|-----|-------------|
| **API** | http://localhost:5000 | N/A |
| **API Swagger** | http://localhost:5000/swagger | N/A |
| **Frontend** | http://localhost:4200 | N/A |
| **RabbitMQ UI** | http://localhost:15672 | `guest` / `guest` |
| **SQL Server** | `localhost:1433` | `sa` / `YourStrong!Passw0rd` |

## API Endpoints

### Public Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/analytics/ingest` | Ingests GA and PSI JSON data, publishes to RabbitMQ |
| POST | `/api/auth/register` | Register a new user |
| POST | `/api/auth/login` | Login and get JWT token |
| GET | `/health` | Health check endpoint |
| GET | `/health/detail` | Detailed health check (JSON) |
| GET | `/metrics` | Prometheus metrics (Prometheus format) |

### Protected Endpoints (Require JWT)

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/reports/overview` | Total statistics across all pages and dates |
| GET | `/api/reports/pages` | Per-page aggregated statistics |
| GET | `/api/metrics` | JSON metrics summary for dashboard |

**Using JWT Token:**
Include the token in the `Authorization` header:
```
Authorization: Bearer <your-jwt-token>
```

## RabbitMQ Configuration

- **Exchange**: `analytics.raw` (Direct type, durable)
- **Queue**: `analytics.raw.q` (durable, with DLQ configuration)
- **Routing Key**: `analytics.raw`
- **Dead Letter Queue**: `analytics.dlq` (for failed messages after retries)

**Message Flow:**
1. API publishes messages to RabbitMQ exchange
2. Messages are routed to the queue
3. Worker consumes messages
4. On failure (after 3 retry attempts), messages go to DLQ

## Database Schema

The system uses SQL Server with three main tables:

- **Users**: Id, Name, Email, PasswordHash, CreatedAt
- **RawData**: Id, Date, Page, Users, Sessions, Views, PerformanceScore, LCPms, ReceivedAt
- **DailyStats**: Id, Date, TotalUsers, TotalSessions, TotalViews, AvgPerformance, LastUpdatedAt

**Migrations**: Database migrations run automatically on API startup.

## Project Structure

```
WebAnalytics/
├── WebAnalytics.Api/          # REST API (Producer)
│   ├── Controllers/           # API endpoints
│   ├── Services/              # Adapters, Combiner, Publisher
│   └── HealthChecks/          # Database and RabbitMQ health checks
├── WebAnalytics.Worker/        # Background Worker (Consumer)
│   └── Services/              # Consumer service with aggregation
├── WebAnalytics.Shared/         # Shared models, DTOs, DbContext
├── WebAnalytics.Frontend/       # Angular frontend (dashboard)
├── WebAnalytics.Tests/          # Unit tests
├── seed/                        # Mock JSON data and seeding script
│   ├── ga/                     # Google Analytics mock files
│   ├── psi/                    # PageSpeed Insights mock files
│   └── seed.ps1                # PowerShell seeding script
├── docker-compose.yml           # Docker Compose configuration
└── README.md                    # This file
```

## Running Tests

```bash
dotnet test
```

Test coverage includes:
- Adapter tests (GA, PSI, Combiner)
- Aggregation tests
- User service tests

## Troubleshooting

### Services Won't Start

1. Check Docker is running: `docker ps`
2. Check for port conflicts (5000, 4200, 15672, 1433)
3. View logs: `docker compose logs`
4. Rebuild if needed: `docker compose up -d --build`

### CORS Errors

If you see CORS errors when accessing the API from the frontend:
- Ensure `docker compose up -d` started all services
- Frontend should use `http://localhost:4200`
- API CORS is configured for `http://localhost:4200` and `http://localhost`

### Database Connection Issues

1. Wait for SQL Server to be healthy: `docker compose ps`
2. Check SQL Server logs: `docker compose logs sqlserver`
3. Verify connection string in `docker-compose.yml`

### RabbitMQ Connection Failures

1. Check RabbitMQ is healthy: `docker compose ps`
2. Access RabbitMQ UI: http://localhost:15672
3. Verify queues exist: `analytics.raw.q` and `analytics.dlq`

### Frontend Can't Connect to API

1. Ensure API is running: `docker compose ps`
2. Check API health: http://localhost:5000/health
3. In Docker, frontend uses Nginx proxy to route `/api/*` to backend
4. If running frontend locally (`ng serve`), ensure API is accessible at `http://localhost:5068`

## Features Implemented

### Required Features
- ✅ Real message broker (RabbitMQ) - no in-memory queues
- ✅ Producer service (API) publishes to RabbitMQ
- ✅ Consumer service (Worker) consumes from RabbitMQ
- ✅ Data aggregation per day
- ✅ JWT authentication for reporting endpoints
- ✅ Docker Compose with all services

### Bonus Features
- ✅ Docker Compose healthchecks
- ✅ Dead-letter queue (DLQ) with reason tracking
- ✅ Unit tests (adapters, aggregator)
- ✅ Angular frontend dashboard
- ✅ Metrics endpoints (`/health`, `/metrics`)
- ✅ README architecture diagram

## Tech Stack

- **Backend**: .NET 8, ASP.NET Core Web API
- **Database**: SQL Server (via EF Core)
- **Message Broker**: RabbitMQ
- **Frontend**: Angular 20
- **Authentication**: JWT
- **Metrics**: Prometheus
- **Logging**: Serilog
- **Documentation**: Swagger/OpenAPI

## License

This project was built as part of the ElectroPi Hiring Quest.

