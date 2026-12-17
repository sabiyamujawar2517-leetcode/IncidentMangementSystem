# IncidentAgent

Starter for a Smart Incident Management System, built as **microservices** on .NET 10. An API gateway routes
each request to the service that owns the data. Each service has its own PostgreSQL database, and services
share events over RabbitMQ. There are two front-ends: Angular and Blazor.

```
 Angular UI (4200) ─┐
                    ├─► API Gateway (5080, YARP): routing, CORS, optional JWT, combined health
 Blazor UI  (5090) ─┘       │
         ┌──────────────────┼──────────────────────────┐
         │ /api/incidents   │ /api/categories          │ /api/users
         ▼                  ▼ /api/services            ▼
   Incidents (5101) ──HTTP─► Catalog (5102)       Users (5103)
         │  └───────────────HTTP (validate ids, names)──┘ ▲
         │                  │                          │  │ HTTP (recipients)
         ▼                  ▼                          ▼  │
   incidents DB        catalog DB                 users DB│
         │                                                │
         └─ outbox ─► RabbitMQ ─► Notifications (5104) ───┘

 Every service ── OpenTelemetry (traces, metrics, logs) ──► Aspire dashboard (18888)
```

| App | Path | URL |
|---|---|---|
| API Gateway (YARP) | `backend/Gateway/IncidentAgent.Gateway` | http://localhost:5080 |
| Incidents service | `backend/Services/Incidents` | http://localhost:5101 |
| Catalog service | `backend/Services/Catalog/IncidentAgent.Catalog.Api` | http://localhost:5102 |
| Users service | `backend/Services/Users/IncidentAgent.Users.Api` | http://localhost:5103 |
| Notifications service | `backend/Services/Notifications/IncidentAgent.Notifications` | http://localhost:5104 (health only) |
| Blazor UI (standalone WebAssembly) | `frontend-blazor/IncidentAgent.BlazorUi` | http://localhost:5090 |
| Angular UI (standalone components, no SSR) | `frontend-angular` | http://localhost:4200 |
| PostgreSQL 17 (Docker) | `docker/docker-compose.yml` | localhost:5432 |
| RabbitMQ 4 (Docker) | `docker/docker-compose.yml` | localhost:5672, UI http://localhost:15672 |
| Aspire dashboard, OpenTelemetry (Docker) | `docker/docker-compose.yml` | http://localhost:18888 |

The front-ends only know the gateway (`apiBaseUrl` / `ApiBaseUrl` = `http://localhost:5080`), so they did not
change when the backend was split up.

## Backend layout

```
backend/
├── Directory.Build.props              net10.0, nullable, implicit usings for every backend project
├── Dockerfile                         one parameterized image for every service
├── set-dev-secrets.sh                 writes DB/RabbitMQ passwords from docker/.env into user secrets
├── smoke-test.sh                      end-to-end test through the gateway
├── BuildingBlocks/
│   ├── IncidentAgent.ServiceDefaults  OpenTelemetry, /health + /health/ready, HttpClient resilience, ProblemDetails
│   ├── IncidentAgent.Contracts        integration events (the only code shared between services)
│   └── IncidentAgent.Messaging        RabbitMQ / MassTransit connection setup
├── Gateway/IncidentAgent.Gateway      YARP routes, CORS, optional JWT, combined readiness
└── Services/
    ├── Incidents/                     Clean Architecture: Domain, Application, Infrastructure, Api
    ├── Catalog/IncidentAgent.Catalog.Api
    ├── Users/IncidentAgent.Users.Api
    └── Notifications/IncidentAgent.Notifications
```

| Service | Owns (its database) | Talks to |
|---|---|---|
| **Incidents** | `Incidents`, `IncidentAssignments`, `IncidentComments`, `IncidentHistory`, `IncidentAttachments`, outbox tables | Catalog and Users over HTTP; publishes events to RabbitMQ |
| **Catalog** | `IncidentCategories`, `ApplicationServices`, `SlaPolicies` | nobody |
| **Users** | `Users` | nobody |
| **Notifications** | no database | consumes events from RabbitMQ; Users over HTTP |
| **Gateway** | no database | forwards to Incidents, Catalog, Users |

The Incidents service keeps the four Clean Architecture projects (`Domain`, `Application`, `Infrastructure`, `Api`).
Catalog, Users and Notifications are small, so each is one project with `Domain` / `Persistence` / `Endpoints` folders.

### How the services work together

- **Data is owned by one service.** The Incidents tables keep `CategoryId`, `ServiceId`, `ReporterId`, `AssigneeId`,
  etc. as plain ids, with no foreign keys into other services' databases.
- **Synchronous lookups (HTTP).** When the Incidents service creates or updates an incident it asks Catalog whether
  the category and service exist and asks Users whether the users exist (one batched `GET /api/users?ids=...`).
  It also gets names for responses this way. Categories and services are cached for 1 minute, and an id that isn't
  in the cache forces one refresh. Every HttpClient has retry, timeout and circuit breaker policies
  (`Microsoft.Extensions.Http.Resilience`). If a service is still unreachable after that, the caller returns **503**
  ProblemDetails. If a referenced record no longer exists in its owning service, its name shows as `(unknown)`.
- **Asynchronous events (RabbitMQ + MassTransit).** Each incident change publishes an integration event
  (`IncidentCreated`, `IncidentUpdated`, `IncidentAssigned`, `IncidentStatusChanged`, `IncidentCommentAdded`).
  Events go through a **transactional outbox**: they are saved in the same transaction as the incident change, and a
  background service delivers them afterwards. That means an event is never lost and never sent for a change that
  was rolled back. The Notifications service consumes them and notifies the reporter or assignee (for now it writes
  the notification to the log). Failed messages are retried 5 times and then moved to an `_error` queue.
- **API gateway (YARP).** It routes by path, handles CORS for the two front-ends, adds `X-Forwarded-*` headers,
  and exposes a combined `/health/ready`. It can validate JWTs at the edge (see [Authentication](#authentication)).
- **Observability.** Every service sends traces (ASP.NET Core, HttpClient, Npgsql, MassTransit, YARP), metrics and
  logs over OTLP. One request shows up as one trace across gateway → Incidents → Catalog/Users → RabbitMQ →
  Notifications in the Aspire dashboard.

MassTransit is pinned to **8.x**, which is Apache-2.0. MassTransit 9 and later need a commercial licence.

## Prerequisites

- .NET SDK 10
- EF Core CLI (only to add migrations): `dotnet tool install -g dotnet-ef`
- Docker (for PostgreSQL, RabbitMQ and the dashboard)
- Node.js 24 LTS and npm
- Angular CLI 22: `npm install -g @angular/cli@22`
- `curl` and `jq` (only for the smoke test)

## Setup

### 1. Passwords

```bash
cp docker/.env.example docker/.env      # then set POSTGRES_PASSWORD and RABBITMQ_PASSWORD
```

### 2. Start the infrastructure

```bash
docker compose -f docker/docker-compose.yml up -d     # postgres, rabbitmq, dashboard
```

### 3a. Run the services with `dotnet run` (for development and debugging)

Store the passwords as user secrets for each service (run once, and again if you change `docker/.env`):

```bash
bash backend/set-dev-secrets.sh
```

Then start each service in its own terminal from the repo root. The order doesn't matter: the gateway reports
`/health/ready` as unhealthy until every service is up.

```bash
dotnet run --project backend/Services/Catalog/IncidentAgent.Catalog.Api
dotnet run --project backend/Services/Users/IncidentAgent.Users.Api
dotnet run --project backend/Services/Incidents/IncidentAgent.Incidents.Api
dotnet run --project backend/Services/Notifications/IncidentAgent.Notifications
dotnet run --project backend/Gateway/IncidentAgent.Gateway
```

In Rider or Visual Studio you can instead create a compound run configuration that starts all five.

### 3b. Or run every service in Docker

```bash
docker compose -f docker/docker-compose.yml --profile apps up -d --build
```

The containers use the same host ports (5080, 5101 to 5104), so use either 3a or 3b, not both.

### 4. Front-ends

```bash
dotnet run --project frontend-blazor/IncidentAgent.BlazorUi

cd frontend-angular
npm install        # first time only
ng serve
```

## Databases and migrations

Each service has its own database on the shared PostgreSQL server. In Development, each service **creates its
database and applies its migrations at startup**, so there is no manual `dotnet ef database update` step.

| Service | Database | Migrations |
|---|---|---|
| Incidents | `incidentagent_incidents` | `backend/Services/Incidents/IncidentAgent.Incidents.Infrastructure/Persistence/Migrations` |
| Catalog | `incidentagent_catalog` | `backend/Services/Catalog/IncidentAgent.Catalog.Api/Persistence/Migrations` |
| Users | `incidentagent_users` | `backend/Services/Users/IncidentAgent.Users.Api/Persistence/Migrations` |

To add a migration:

```bash
# Incidents
dotnet ef migrations add <Name> \
  --project backend/Services/Incidents/IncidentAgent.Incidents.Infrastructure \
  --startup-project backend/Services/Incidents/IncidentAgent.Incidents.Api \
  --output-dir Persistence/Migrations

# Catalog (same for Users with its own path)
dotnet ef migrations add <Name> \
  --project backend/Services/Catalog/IncidentAgent.Catalog.Api \
  --output-dir Persistence/Migrations
```

Each DbContext has an `IDesignTimeDbContextFactory`, so the EF tools don't need RabbitMQ or secrets.

The old monolith database `incidentagent` is left untouched and no service uses it any more. Its data is **not**
copied into the new databases. Drop it when you no longer need it:
`docker exec incidentagent-postgres dropdb -U incidentagent incidentagent`. (`POSTGRES_DB` still names it, because
the Postgres image needs a default database.)

### Dev seed data

In Development, Catalog and Users seed idempotent data at startup:

- Catalog. Categories: Hardware, Software, Network, Access, Application Error (`3f1a7c52-…5e01`). Services:
  Customer Portal, Payments API, Email Service, Internal HR System, Payment API (`7d2e9a10-…6f02`). SLA policies
  for P1 to P4.
- Users: Alex Reporter, Sam Engineer, Jordan Lead, Admin User (`a9c4e8b3-1d7f-4a2c-b5e9-3c4d5e6f7a03`)

Blazor UI pages:

| Page | Route |
|---|---|
| Dashboard | `/` |
| Incidents list | `/incidents` |
| Incident details | `/incidents/{id}` |
| Categories | `/categories` |
| Services | `/services` |
| API check | `/api-check` |

## Endpoints (all through the gateway, http://localhost:5080)

### Incidents service (`/api/incidents`)

| Method | Path | Description |
|---|---|---|
| `POST` | `/api/incidents` | Create an incident (returns 201 with `INC-<year>-<000001>` number, status `Open`) |
| `GET` | `/api/incidents` | Paged list. Query: `page`, `pageSize` (1 to 100, default 20), `status`, `priority`, `categoryId`, `serviceId`, `assignedToId` |
| `GET` | `/api/incidents/{id}` | Get one incident |
| `PUT` | `/api/incidents/{id}` | Update title, description, priority, category, service |
| `POST` | `/api/incidents/{id}/assign` | Assign to a user (moves `Open` to `Assigned`) |
| `POST` | `/api/incidents/{id}/status` | Change status (`newStatus`, optional `actorUserId`, `note`) |
| `POST` | `/api/incidents/{id}/comments` | Add a comment |
| `GET` | `/api/incidents/{id}/history` | Field change history |

Enums are sent as strings. `Priority` is `P1Critical`, `P2High`, `P3Medium` or `P4Low`.

Allowed status transitions (anything else returns 409):

| From | To |
|---|---|
| Open | Assigned, Investigating, Closed |
| Assigned | Investigating, Pending, Open |
| Investigating | Pending, Resolved, Assigned |
| Pending | Investigating, Resolved |
| Resolved | Closed, Investigating |
| Closed | (none; closed incidents cannot be updated or commented on) |

Errors use ProblemDetails: 400 for validation errors or malformed JSON, 404 for an unknown id, 409 for a rule
violation, 503 when a service the request depends on cannot be reached.

### Catalog service

- `GET /api/categories`, `GET /api/categories/{id}`
- `GET /api/services`, `GET /api/services/{id}`
- `GET /api/sla-policies`

### Users service

- `GET /api/users`: every user, ordered by email
- `GET /api/users?ids=<id>&ids=<id>`: only those users (unknown ids are left out, at most 200 ids)
- `GET /api/users/{id}`

### Integration events (RabbitMQ)

Defined in `backend/BuildingBlocks/IncidentAgent.Contracts`. Only add properties; renaming or moving a type breaks
routing.

| Event | Published when | Consumed by |
|---|---|---|
| `IncidentCreated` | incident created | Notifications → reporter |
| `IncidentUpdated` | title, description, priority, category or service updated | (none yet) |
| `IncidentAssigned` | incident (re)assigned | Notifications → assignee |
| `IncidentStatusChanged` | status changed (including Open → Assigned on assign) | Notifications → reporter, unless they made the change |
| `IncidentCommentAdded` | comment or status note added | (none yet) |

### Health and other endpoints

Every service, and the gateway, exposes:

- `GET /health` liveness: returns 200 if the process is up
- `GET /health/ready` readiness as JSON. For a service it covers its own dependencies (PostgreSQL, RabbitMQ).
  For the gateway it covers every downstream service.
- `GET /openapi/v1.json` OpenAPI document (Development only, per service: e.g. http://localhost:5101/openapi/v1.json)

The gateway also serves `GET /api/hello`, which returns `{ "message": "Hello from IncidentAgent API", "timeUtc": "..." }`.

CORS is handled only by the gateway and allows `http://localhost:5090` and `http://localhost:4200`
(`Cors:AllowedOrigins`). The services aren't meant to be called from a browser.

## Authentication

The gateway can validate JWT bearer tokens at the edge. It is **off by default** because the UIs don't have a login
yet. To turn it on, set the identity provider (any OpenID Connect issuer: Keycloak, Entra ID, Auth0, ...) in the
gateway configuration:

```json
"Authentication": { "Authority": "https://<your-issuer>", "Audience": "<api-audience>" }
```

When it is on, every proxied `/api/*` request needs a valid token. `/health*` and `/api/hello` stay open. The token
is forwarded to the services unchanged. The services trust the gateway and don't validate it again, so in
production don't expose the service ports outside the internal network. Both UIs need a login flow that attaches
the token before you turn this on.

## Smoke test

With the gateway and every service running:

```bash
bash backend/smoke-test.sh
# or against another host:
BASE=http://localhost:5080 bash backend/smoke-test.sh
```

The script goes through the gateway. It tests create, list and paging, update, assign, valid and invalid status
changes, comments, history, the closed-incident rules, validation errors, 404, concurrent incident numbering,
health checks, the Users batch lookup, SLA policies, and cross-service validation (unknown category or reporter).
It prints `ALL PASSED` or exits with code 1.

To see the events, open the RabbitMQ UI (http://localhost:15672, user `incidentagent`) or the Notifications logs in
the dashboard (http://localhost:18888).

## Configuration

| Setting | Where |
|---|---|
| Service addresses (`Services:Incidents`, `Services:Catalog`, `Services:Users`, `Services:Notifications`) | `appsettings.json` of the gateway, Incidents and Notifications; overridden in `docker-compose.yml` |
| Database connection (`ConnectionStrings:Postgres`) | each service's `appsettings.json` (no password) + user secrets (`set-dev-secrets.sh`) |
| RabbitMQ (`RabbitMq:Host`, `Port`, `Username`, `Password`) | `appsettings.json` of Incidents and Notifications + user secrets for the password |
| OpenTelemetry export (`OTEL_EXPORTER_OTLP_ENDPOINT`) | `launchSettings.json` (`http://localhost:4317`); nothing is exported when it is unset |
| CORS origins (`Cors:AllowedOrigins`), JWT (`Authentication:*`) | gateway `appsettings.json` |
| Docker passwords (`POSTGRES_PASSWORD`, `RABBITMQ_PASSWORD`) | `docker/.env` (git-ignored) |
| Blazor API base URL | `frontend-blazor/IncidentAgent.BlazorUi/wwwroot/appsettings.json` (`ApiBaseUrl`, the gateway) |
| Angular API base URL | `frontend-angular/src/environments/environment*.ts` (`apiBaseUrl`, the gateway) |

## Build

```bash
dotnet build IncidentAgent.slnx
cd frontend-angular && ng build
```
