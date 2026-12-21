# dZENcode Test Task ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â Comments SPA

A full-stack single-page application for threaded comments,
with asynchronous attachment processing, real-time updates
and a reproducible Docker-based environment.

## Quick Start

### Requirements

- Docker with Linux container support
- Docker Compose v2
- Internet access for the initial image and dependency downloads
- Recommended: 8 GB of memory available to Docker

No local .NET SDK, Node.js, SQL Server, Redis, RabbitMQ
or AWS account is required to run the application.

### Run the Application

```bash
git clone https://github.com/bondarunko-dev/dZENcode-test-task.git
cd dZENcode-test-task
docker compose up -d --build
```

Open http://localhost:8080 in your browser.

The initial startup may take several minutes.

Database migrations and object storage initialization
are performed automatically.

### Verify Application Health

- Liveness: http://localhost:8080/health/live
- Readiness: http://localhost:8080/health/ready

```bash
docker compose ps -a
```

The migrator and storage-init containers are expected
to complete successfully and exit with code 0.

### Stop the Application

```bash
docker compose stop
```

### Restart the Application

```bash
docker compose up -d
```

Database records and stored attachments are preserved
in Docker volumes.

## Features

- Root comments and nested replies
- Pagination with 25 root comments per page
- Sorting by user name, email and creation date
- Newest comments displayed first by default
- Server-side input validation
- Redis-backed, single-use CAPTCHA
- Restricted XHTML formatting
- Image and text file attachments
- Image resizing and lightbox preview
- Background attachment processing with retries
- Real-time comment and attachment updates via SignalR
- GraphQL comment queries
- REST API
- Redis cache-aside with generation-based invalidation
- RabbitMQ event publishing
- Transactional outbox
- Responsive React user interface
- Infrastructure health checks

## Technology Stack

| Component | Technology |
| --- | --- |
| Backend | ASP.NET Core, .NET 11 |
| Persistence | Entity Framework Core, SQL Server 2022 |
| Frontend | React, TypeScript, Vite |
| Cache and CAPTCHA | Redis |
| Messaging | RabbitMQ |
| Real-time communication | SignalR |
| Query API | GraphQL, Hot Chocolate |
| Object storage | RustFS, S3-compatible API |
| Image processing | Magick.NET |
| Reverse proxy | Nginx |
| Automated testing | xUnit, Testcontainers |
| Performance testing | k6 |
| Infrastructure | Docker Compose |

RustFS provides local S3-compatible object storage
without requiring an AWS account or a LocalStack license.

## Architecture

The backend follows a layered Clean Architecture approach
with CQRS-style application handlers.

- **Domain** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â entities, business rules and domain events.
- **Application** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â use cases, validation and abstractions.
- **Infrastructure** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â database, cache, messaging and storage.
- **API** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â REST, GraphQL, SignalR and HTTP middleware.
- **Worker** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â background attachment and outbox processing.
- **Migrator** ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã‚Â database initialization and migrations.

SQL Server is the primary source of truth.

Integration events are persisted using the transactional
outbox pattern and subsequently published to RabbitMQ.

Redis accelerates comment queries and stores temporary
CAPTCHA challenges.

[Detailed architecture documentation](docs/architecture/README.md)

## Attachment Restrictions

| Property | Limit |
| --- | --- |
| Image formats | JPG, PNG, GIF |
| Original image size | 10 MiB |
| Original image dimensions | 4096 x 4096 pixels |
| Processed image dimensions | Up to 320 x 240 pixels |
| Text file format | TXT |
| Text file size | 100 KiB |

Attachments are processed asynchronously.

## Configuration

Default Docker Compose credentials are intended exclusively
for local development and QA.

To override them, create a `.env` file using
[.env.example](.env.example) as a template.

The default Docker Compose configuration exposes only
the application's HTTP port on the local machine.

### Development Environment

Additional infrastructure ports can be exposed locally:

```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

| Service | Local address |
| --- | --- |
| Application | http://localhost:8080 |
| SQL Server | localhost:1434 |
| Redis | localhost:6380 |
| RabbitMQ | localhost:5672 |
| RabbitMQ Management | http://localhost:15672 |
| S3 API | http://localhost:9000 |
| RustFS Console | http://localhost:9001 |

## API

| Method | Endpoint | Description |
| --- | --- | --- |
| GET | /api/comments | Paginated root comments |
| GET | /api/comments/{id} | Comment details |
| GET | /api/comments/{id}/replies | Direct replies |
| POST | /api/comments | Create a comment |
| GET | /api/captcha | Generate a CAPTCHA challenge |
| GET | /api/attachments/{id}/content | Retrieve processed attachment |
| POST | /graphql | GraphQL queries |
| GET | /health/live | Liveness check |
| GET | /health/ready | Readiness check |

SignalR hub: `/hubs/comments`.

## Requirements Coverage

[Requirements coverage matrix](docs/requirements/README.md)

## Manual QA

[QA verification checklist](docs/qa/README.md)

## Automated Testing

### Backend

Requires the .NET SDK and a running Docker engine.

```bash
dotnet test backend/Comments.slnx --configuration Release
```

Integration tests use isolated Testcontainers infrastructure.

### Frontend

Requires Node.js and npm.

```bash
cd frontend
npm ci
npm run build
npm run lint
```

### Final Verification — December 21, 2026

| Check | Result |
| --- | --- |
| Backend automated tests | 429 passed, 0 failed, 0 skipped |
| Frontend dependency installation | Passed |
| Frontend production build | Passed |
| Frontend lint | Passed |
| Docker Compose configuration | Passed |
| Application liveness and readiness | Healthy |
| NuGet dependency vulnerability audit | No known vulnerabilities reported |
| npm dependency vulnerability audit | No known vulnerabilities reported |

Dependency audit results reflect the package sources
and advisory databases available at the time of verification.

## Database Documentation

- [Database schema and design](docs/database/README.md)
- [Indexing strategy](docs/database/indexes.md)
- [SQL Server migration script](docs/database/schema.sql)
- [MySQL Workbench model](docs/database/schema.mwb)
- [MySQL Workbench import script](docs/database/mysql-workbench.sql)
- [Mermaid ER diagram](docs/database/schema.mmd)

The runtime database uses SQL Server.
The MySQL Workbench files are provided for schema visualization.

## Performance Testing

Reproducible k6 scenarios were executed against a database
containing 1,000,000 initially seeded comments.

| Scenario | Target throughput | HTTP errors |
| --- | ---: | ---: |
| Write | 15 requests/s | 0% |
| Read | 30 requests/s | 0% |
| Mixed | 35 requests/s | 0% |
| Peak | 60 requests/s | 0% |

All four warmed-up scenarios passed their configured thresholds.

The tests also verified successful processing of
5,536 generated outbox events without pending or failed events
at the final verification point.

See the [performance report](docs/performance/README.md)
for methodology, latency measurements, resource usage,
initial cold-run results, limitations and reproduction steps.

The results demonstrate measured local throughput,
not a completed 24-hour endurance test.
