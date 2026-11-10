# CRM Platform

Enterprise-grade **Customer Relationship Management** system built for scale:
**.NET 10 · Clean Architecture · CQRS · Result pattern · SQL Server · Redis · Hangfire · OpenTelemetry · Next.js (SSR)**.

Author: **Ahmed yasseer**

---

## Table of contents

1. [Features](#features)
2. [Architecture](#architecture)
3. [Performance techniques](#performance-techniques)
4. [Project structure](#project-structure)
5. [Running locally](#running-locally)
6. [Running the full stack (Docker)](#running-the-full-stack-docker)
7. [Configuration](#configuration)
8. [API overview](#api-overview)
9. [Security](#security)
10. [Backups & disaster recovery](#backups--disaster-recovery)
11. [Testing](#testing)
12. [Observability](#observability)
13. [Scaling guide](#scaling-guide)
14. [Adding a new feature](#adding-a-new-feature)

---

## Features

| Area | Capabilities |
|---|---|
| **Accounts** | Companies & contacts, duplicate detection (e-mail / domain), tags, owners, soft delete |
| **Marketing** | Leads with automatic **lead scoring**, one-click **lead conversion** (contact + company + deal in one transaction), **campaigns** with cost-per-lead and **ROI** |
| **Sales** | Multiple **pipelines** & stages, **Kanban deal board** (drag & drop), win/lose with reasons, **quotes / line items** from a product catalog, weighted forecast |
| **Service** | **Tickets** with sequential numbers (TCK-1001), priorities, **SLA deadlines**, first-response tracking, SLA-breach alerts |
| **Productivity** | Activities (tasks, calls, meetings, e-mails, notes), timelines per record, "my agenda", **due-date reminders** |
| **Collaboration** | **Real-time notifications** (SignalR), e-mail notifications, file attachments (images auto-converted to **AVIF/WebP**) |
| **Insights** | Dashboard KPIs (pipeline, win rate, revenue per month, lead sources, SLA health), **global search with autocomplete** |
| **Data** | CSV **import/export** (background jobs), full **audit log** (who changed what, old → new values) |
| **Integrations** | Signed (HMAC-SHA256) **outgoing webhooks** for CRM events, retried automatically |
| **Security** | JWT + rotating refresh tokens (reuse detection), role-based policies (Admin / Manager / SalesRep / Support), rate limiting, httpOnly cookies in the web app |

---

## Architecture

```
                         ┌──────────────────────────── nginx (load balancer + edge cache) ───────────────────────────┐
 Browser ──HTTPS──▶      │   /            → web ×2 (Next.js SSR)        /api/v1  → api ×3      /hubs → api (sticky)   │
                         └───────────────────────────────────────────────────────────────────────────────────────────┘
                                   │                                               │
                         Next.js (BFF proxy, SSR)                         ASP.NET Core minimal APIs
                                                                                    │ MediatR (CQRS)
                                                                 ┌──────────────────┼──────────────────┐
                                                             Commands            Queries           Domain events
                                                         (write DbContext)  (read DbContext +     (outbox table)
                                                                             Hybrid cache)              │
                                                                 └────────┬─────────┘                    ▼
                                                                    SQL Server ◀──── Worker ×2 (Hangfire + outbox processor)
                                                                    Redis (L2 cache, SignalR backplane, data-protection keys)
```

### Clean Architecture layers

| Layer | Project | Depends on | Contains |
|---|---|---|---|
| Domain | `Crm.Domain` | nothing | Entities, value objects, business rules, domain events, `Result`/`Error` |
| Application | `Crm.Application` | Domain | Use cases (commands/queries/handlers/validators), pipeline behaviors, jobs, abstractions |
| Infrastructure | `Crm.Infrastructure` | Application | EF Core/SQL Server, Redis cache, Hangfire, JWT, SMTP, storage, image encoding, OpenTelemetry |
| Hosts | `Crm.Api`, `Crm.Worker` | Infrastructure | HTTP endpoints, background processing |

The rules are **enforced by tests** (`tests/Crm.ArchitectureTests`): the domain cannot reference EF Core,
the application layer cannot reference infrastructure, handlers/validators must be `internal sealed`,
every command/query must have a handler, etc.

### CQRS — one file per responsibility

```
Features/Contacts/
├── ContactDtos.cs
├── CreateContact/
│   ├── CreateContactCommand.cs            ← the message (record)
│   ├── CreateContactCommandValidator.cs   ← FluentValidation rules
│   └── CreateContactCommandHandler.cs     ← the use case
├── GetContacts/
│   ├── GetContactsQuery.cs
│   ├── GetContactsQueryValidator.cs
│   └── GetContactsQueryHandler.cs
└── ...
```

* **Commands** change state, use the change-tracked **write** `DbContext`, and declare which cache tags they invalidate.
* **Queries** never change state, use a **no-tracking read** `DbContext` (pointable to a readable secondary replica) and project
  straight to DTOs (`SELECT` only the needed columns).

### Result pattern

Handlers return `Result` / `Result<T>` instead of throwing for expected failures
(`NotFound`, `Conflict`, `Validation`, …). `ResultExtensions.ToHttp()` is the **single place** that maps them
to HTTP status codes + RFC 7807 problem details — so every endpoint behaves the same.

### Request pipeline (MediatR behaviors)

```
RequestLoggingBehavior  → OpenTelemetry span + latency histogram + slow-request warning (> 500 ms)
ValidationBehavior      → FluentValidation; invalid input never reaches the database
CacheInvalidationBehavior → after a successful command, evicts every cache entry with its tags
Handler
```

---

## Performance techniques

| Technique | Where |
|---|---|
| **Database indexes** | Unique *filtered* indexes (`WHERE [IsDeleted] = 0`), composite indexes per screen (e.g. `(StageId, Amount)` for the board), **filtered** indexes (pending reminders, open SLA, unread notifications, pending outbox), narrow search indexes on every searched text column — see `Persistence/Configurations` |
| **No N+1 queries** | Projections with correlated sub-queries in ONE statement; Kanban top-N per stage via a single `CROSS APPLY` query; batch look-ups with `IN (...)`; `AsSplitQuery` for collections |
| **Select only needed columns** | Every query projects to a DTO; `PasswordHash` never leaves the database |
| **Pagination** | Offset paging for grids, **keyset (cursor) paging on sequential GUIDs** for feeds/timelines/audit (constant speed at any depth) |
| **Caching** | `HybridCache`: in-memory L1 + **Redis** L2, **stampede protection**, **tag-based invalidation** |
| **Connection pooling** | SqlClient pool (min/max sizes, connect-retry, no MARS overhead) + **DbContext pooling** |
| **SQL Server-friendly keys** | `SequentialGuid` puts the timestamp in the bytes SQL Server sorts first → inserts append to the clustered index (no page splits / fragmentation) and `ORDER BY Id` = creation order |
| **Parallel independent queries** | Dashboard, board, search and notifications run independent queries with `Task.WhenAll` on separate pooled contexts |
| **Background jobs** | Images, e-mails, webhooks, CSV import/export, lead scoring, reminders, SLA checks → **Hangfire** worker; domain events via a **transactional outbox** |
| **Timeouts for external APIs** | Webhook `HttpClient`: per-attempt (5 s) + total (15 s) timeout, retries with jitter, **circuit breaker**; SMTP timeout; 10 s timeout on every front-end call |
| **Set-based writes** | `ExecuteUpdate` / `ExecuteDelete` for bulk changes (mark all read, revoke tokens, cleanup) |
| **Response compression** | Brotli + Gzip in the API, gzip at the load balancer |
| **Load balancing** | nginx `least_conn` across API / web replicas, DNS re-resolution for scaling, sticky only for SignalR |
| **CDN / edge cache** | Uploaded files (immutable random names) and Next.js hashed assets cached at the edge; `CDN_URL` → `assetPrefix` |
| **Modern images** | Uploads → **AVIF + WebP + thumbnail** (EXIF stripped, max 2048 px); front-end uses `<picture>` and `next/image` |
| **SSR + streaming** | Next.js Cache Components / Partial Prerendering: static shell instantly, data streamed behind `<Suspense>` |
| **Skeleton loading** | Layout-matching skeletons for tables, KPIs, charts, deal board |
| **Debounced autocomplete** | 300 ms debounce, `AbortController` cancels stale requests, per-term memo |
| **Lazy loading** | Charts (`next/dynamic`), SignalR client (on idle), images `loading="lazy"` |
| **No unnecessary re-renders** | React Compiler auto-memoisation, optimistic UI on the board |
| **No duplicated API code** | One `ToHttp()` mapper, endpoint groups bind commands/queries directly, one front-end data layer + one generic BFF proxy |
| **Runtime** | Server GC, Tiered PGO, invariant globalization, source-generated logging |

---

## Project structure

```
├── src/
│   ├── Crm.Domain/            # entities, rules, events, Result
│   ├── Crm.Application/       # CQRS features, behaviors, jobs, abstractions
│   ├── Crm.Infrastructure/    # EF Core, Redis, Hangfire, JWT, storage, OTel
│   ├── Crm.Api/               # minimal-API host (+ SignalR hub)
│   └── Crm.Worker/            # background worker (Hangfire server + outbox)
├── tests/
│   ├── Crm.UnitTests/         # domain + application rules
│   ├── Crm.ArchitectureTests/ # layer & convention rules
│   └── Crm.IntegrationTests/  # real API + SQL Server + Redis (Testcontainers)
├── web/                       # Next.js front-end (SSR)
├── deploy/                    # nginx load balancer, encrypted backup service
├── docker-compose.yml         # full stack
└── .github/workflows/ci.yml   # build, tests, front-end, Docker images
```

---

## Running locally

Prerequisites: **.NET 10 SDK**, **Node 22**, **SQL Server** (any edition: Express, Developer, LocalDB or Docker).
Redis is optional in development (an in-memory cache is used when `ConnectionStrings:Redis` is empty).

1. Point `ConnectionStrings:Database` in `src/Crm.Api/appsettings.Development.json` (and the Worker's) to your server:

| Your SQL Server | Connection string |
|---|---|
| Default instance (Windows auth) | `Server=.;Database=CrmDb;Trusted_Connection=True;TrustServerCertificate=True` *(default)* |
| SQL Express | `Server=.\\SQLEXPRESS;Database=CrmDb;Trusted_Connection=True;TrustServerCertificate=True` |
| Visual Studio LocalDB | `Server=(localdb)\\MSSQLLocalDB;Database=CrmDb;Trusted_Connection=True` |
| SQL login | `Server=.;Database=CrmDb;User Id=crm;Password=…;TrustServerCertificate=True` |
| Docker (`docker compose -f docker-compose.dev.yml up -d`) | `Server=localhost,1433;Database=CrmDb;User Id=sa;Password=Dev_Passw0rd!;TrustServerCertificate=True` |

(Backslashes are doubled because the value lives in a JSON file.)

The database **CrmDb is created automatically** (migrations + seed data) the first time the API starts.

```bash
# 1. (optional) SQL Server + Redis + Jaeger in Docker instead of a local install
docker compose -f docker-compose.dev.yml up -d

# 2. API  (creates the schema + seed data on first start in Development)
dotnet run --project src/Crm.Api          # http://localhost:5080  — API docs: /scalar/v1

# 3. worker (background jobs, outbox, reminders)
dotnet run --project src/Crm.Worker

# 4. front-end
cd web && cp .env.example .env.local && npm ci && npm run dev   # http://localhost:3000
```

Default login in development: **admin@crm.local / Admin123!**. In Production the API refuses to start
with this sample password or a weak JWT key (see [Security](#security)).

---

## Running the full stack (Docker)

```bash
cp .env.example .env          # fill in every REQUIRED secret (MSSQL_SA_PASSWORD, REDIS_PASSWORD, JWT_SIGNING_KEY, ADMIN_PASSWORD) (compose refuses to start otherwise)
docker run --rm alpine sh -c "apk add -q age && age-keygen" > backup-key.txt   # backup key pair (keep OFFLINE)
#   → put the "public key: age1…" value into BACKUP_AGE_RECIPIENT in .env
docker compose up -d --build
```

| URL | What |
|---|---|
| http://localhost:8080 | CRM (through the nginx load balancer) |
| http://localhost:16686 | Jaeger — distributed traces |

The stack runs **3 API**, **2 web** and **2 worker** replicas. Scale any of them:

```bash
docker compose up -d --scale api=6 --scale worker=4
```

---

## Configuration

| Key | Description |
|---|---|
| `ConnectionStrings:Database` | SQL Server (primary) |
| `ConnectionStrings:ReadReplica` | Optional readable secondary (Always On AG, `ApplicationIntent=ReadOnly`) for queries; falls back to the primary |
| `ConnectionStrings:Redis` | Redis (L2 cache, SignalR backplane, data-protection keys). Optional in dev |
| `Jwt:SigningKey` | **≥ 32 chars**, keep secret |
| `Jwt:AccessTokenMinutes` / `Jwt:RefreshTokenDays` | Token lifetimes |
| `Storage:RootPath` / `Storage:PublicBaseUrl` | File storage folder and public (CDN) base URL |
| `Smtp:*` | SMTP server; when `Smtp:Host` is empty e-mails are only logged |
| `Cors:Origins` | Allowed browser origins |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | OTLP collector (Jaeger, Grafana, Aspire dashboard, ...) |
| `Database:InitializeOnStartup` | Apply schema + seed on start (true in Development) |
| Web: `API_URL`, `NEXT_PUBLIC_API_URL`, `CDN_URL` | See `web/.env.example` |

---

## API overview

All routes are under `/api/v1` and require a bearer token (except login/refresh).

| Resource | Endpoints |
|---|---|
| Auth | `POST /auth/login` · `POST /auth/refresh` · `POST /auth/logout` · `GET /auth/me` · `POST /auth/change-password` |
| Users / Teams | `GET/POST /users` · `PUT /users/{id}` · `POST /users/{id}/unlock` · `GET/POST /teams` |
| Companies | `GET/POST /companies` · `GET/PUT/DELETE /companies/{id}` |
| Contacts | `GET/POST /contacts` · `GET/PUT/DELETE /contacts/{id}` · `POST /contacts/export` · `POST /contacts/import` |
| Leads | `GET/POST /leads` · `GET/PUT/DELETE /leads/{id}` · `POST /leads/{id}/convert` |
| Pipelines | `GET/POST /pipelines` |
| Deals | `GET/POST /deals` · `GET /deals/board` · `GET/PUT/DELETE /deals/{id}` · `PATCH /deals/{id}/stage` · `POST /deals/{id}/win` · `POST /deals/{id}/lose` · `POST/DELETE /deals/{id}/line-items` |
| Products | `GET/POST /products` · `PUT /products/{id}` |
| Campaigns | `GET/POST /campaigns` · `PUT /campaigns/{id}` · `PATCH /campaigns/{id}/status` |
| Activities | `GET/POST /activities` · `PUT/DELETE /activities/{id}` · `POST /activities/{id}/complete` |
| Tickets | `GET/POST /tickets` · `GET/PUT /tickets/{id}` · `PATCH /tickets/{id}/assignee` · `PATCH /tickets/{id}/status` |
| Attachments | `GET/POST /attachments` · `DELETE /attachments/{id}` |
| Notifications | `GET /notifications` · `POST /notifications/read` · WebSocket hub `/hubs/notifications` |
| Search / Dashboard | `GET /search?term=` · `GET /dashboard` |
| Admin | `GET/POST/DELETE /webhooks` · `GET /audit-logs` |
| Health | `GET /health/live` · `GET /health/ready` |

Errors use **RFC 7807** (`application/problem+json`) with a stable `code` and the `traceId`.

### Webhooks

Events: `company.created`, `contact.created`, `lead.converted`, `deal.stage_changed`, `deal.won`, `deal.lost`,
`ticket.created`, `ticket.assigned` (or `*`). Each request carries:

```
X-Crm-Event:     deal.won
X-Crm-Timestamp: 1767225600
X-Crm-Signature: sha256=HMAC_SHA256(secret, "{timestamp}.{body}")
```

---

## Security

| Layer | Protection |
|---|---|
| **Passwords** | PBKDF2 (ASP.NET Core Identity hasher, salted, 100k+ iterations); policy: 8+ chars, upper, lower, digit |
| **Brute force** | Account **lockout** after 5 wrong passwords (15 min, checked before the password is verified) + per-IP rate limit on login/refresh; admins can unlock: `POST /users/{id}/unlock` |
| **Sessions** | 15-min JWT access tokens + rotating refresh tokens (stored hashed, reuse ⇒ whole family revoked); password change signs out every device |
| **Browser** | Tokens only in **httpOnly** cookies (never readable by JavaScript), `SameSite=Lax`, `Secure` in production |
| **Authorization** | Role policies (Admin / Manager / SalesRep / Support) on every route group; the API is deny-by-default (`RequireAuthorization` on `/api/v1`) |
| **Headers** | API: strict CSP (`default-src 'none'`), HSTS, `nosniff`, `X-Frame-Options: DENY`, Permissions-Policy, CORP. Web: CSP, HSTS, frame denial |
| **Input** | FluentValidation on every command/query; parameterised SQL only (EF Core); upload type/size allow-list; CSV formula-injection escaping |
| **Errors** | RFC 7807 responses with a trace id — never stack traces |
| **Fail-fast config** | In Production the API **refuses to start** with a sample/short JWT key or the sample admin password |
| **Infrastructure** | SQL Server/Redis on an **internal Docker network** (no ports, no internet), Redis password + dangerous commands disabled, TLS (`Encrypt=True`) to SQL Server, app containers non-root with all capabilities dropped, secrets only from `.env` |
| **Audit** | Every create/update/delete stored with user, trace id and old → new values; webhooks signed with HMAC-SHA256 |

**Production checklist:** terminate TLS at the load balancer (or a cloud LB), set strong values for every secret in `.env`,
restrict `Cors:Origins` to your domain, keep `backup-key.txt` offline, and enable off-site backups.

---

## Backups & disaster recovery

The `backup` service (in `docker-compose.yml`) runs **every night at 02:00 UTC** (`BACKUP_CRON`) and once at start-up:

1. `BACKUP DATABASE … WITH CHECKSUM, COPY_ONLY` — online and consistent, no downtime, and it does not
   disturb any backup chain your DBA already runs
2. **verifies** the backup is readable (`RESTORE VERIFYONLY WITH CHECKSUM`)
3. archives uploaded files (attachments, exports)
4. **encrypts** both with [age](https://age-encryption.org) to a **public key** — the server can create backups but
   **cannot read them**; only the private key you keep offline can (a hacked server does not leak old backups)
5. writes SHA-256 checksums, deletes local copies older than `BACKUP_RETENTION_DAYS` (default 14)
6. optionally copies them **off-site** to any S3-compatible bucket (`BACKUP_S3_URI`, AWS / R2 / MinIO / Wasabi) — 3-2-1 rule

The container is reported **unhealthy** if no backup succeeded in the last 26 hours, so monitoring catches silent failures.
CI runs a real **backup → drop table → restore** drill on every push and checks the dump is unreadable without the key.

### Restore

```bash
docker compose stop api worker                       # nothing writes during the restore
ls backups/                                          # pick a timestamp, e.g. 20261110T020000Z
docker compose run --rm --entrypoint restore.sh \
  -v "$PWD/backup-key.txt:/run/secrets/backup-key.txt:ro" \
  backup 20261110T020000Z --files                    # --files also restores attachments
docker compose start api worker
```

Manual backup at any time: `docker compose exec backup backup.sh`.

> Need a recovery point of minutes instead of a day? Add WAL archiving / point-in-time recovery
> (FULL recovery model + transaction-log backups every few minutes) or use Azure SQL / RDS for SQL Server with PITR.

---

## Testing

```bash
dotnet test tests/Crm.UnitTests
dotnet test tests/Crm.ArchitectureTests
dotnet test tests/Crm.IntegrationTests     # needs Docker (Testcontainers starts SQL Server + Redis)
cd web && npx eslint src && npx tsc --noEmit && npm run build
```

CI (`.github/workflows/ci.yml`) runs all of the above, a backup/restore drill and the Docker image builds on every push.

---

## Observability

* **Traces** — every HTTP request, SQL statement (SqlClient), outgoing HTTP call, CQRS handler and outbox
  message is a span; traces continue from the API into the worker (trace context stored with outbox events).
* **Metrics** — `crm.request.duration` (per command/query), `crm.request.slow`, `crm.request.failed`,
  ASP.NET Core, Kestrel, HttpClient, runtime and SqlClient metrics.
* **Slow spots** — handlers > 500 ms and SQL > 200 ms are logged and tagged (`crm.slow`, `db.slow`);
  on the server use Query Store (on by default for new databases since SQL Server 2022) to find regressions.
* **Health** — `/health/live` (process) and `/health/ready` (SQL Server + Redis) for the load balancer / orchestrator.
* **Jobs** — Hangfire dashboard at `/jobs` (local only in development, admins in production).

---

## Scaling guide

1. **Stateless API** — JWT auth, Redis-backed cache/SignalR/data-protection → add API replicas freely.
2. **Workers** scale independently; the outbox uses `UPDLOCK, READPAST` row locks, Hangfire distributes jobs.
3. **Reads** — set `ConnectionStrings:ReadReplica` to an Always On readable secondary; every query already uses the read context.
4. **Connections** — keep `replicas × Max Pool Size` well below the server's worker threads; monitor `sys.dm_exec_sessions`.
5. **Storage** — swap `LocalFileStorage` for S3 / Azure Blob (implement `IFileStorage`) and point `Storage:PublicBaseUrl` at the CDN.
6. **Very large tables** — partition `AuditLogs` / `Notifications` by month (table partitioning, append-only).

---

## Adding a new feature

1. Domain: add/extend the entity and its business methods + errors.
2. Application: `Features/<Area>/<UseCase>/` with `…Command|Query.cs`, `…Validator.cs`, `…Handler.cs`
   (implement `ICacheInvalidator` on commands that make cached data stale).
3. Infrastructure: mapping + indexes in `Persistence/Configurations`.
4. API: one line per route in the feature's `IEndpointGroup` using `.ToHttp()`.
5. Tests: unit tests for rules; the architecture tests check the conventions automatically.
