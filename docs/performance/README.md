# Performance and Scalability

## Objective

The application is designed to support a workload of:

- 1,000,000 comments per 24 hours.
- 100,000 daily active users.
- Approximately 11.57 comment submissions per second on average.

Daily active users must not be interpreted as concurrent connections.

## Test Environment

| Component | Configuration |
|---|---|
| Host environment | Docker Desktop, Linux containers, WSL2 |
| Available CPUs | 12 logical CPUs |
| Available Docker memory | 7.598 GiB |
| SQL Server | SQL Server 2022 Developer Edition |
| SQL Server container memory limit | 3 GiB |
| SQL Server memory configuration | 2048 MB |
| Backend | ASP.NET Core, .NET 11 |
| Database access | Entity Framework Core |
| Cache | Redis |
| Message broker | RabbitMQ |
| Object storage | RustFS, S3-compatible |
| Load generator | Grafana k6 2.4.0 |

The load tests were executed on December 21, 2026.

A separate Docker Compose project named `dzen-comments-load`
was used to isolate test data from the regular development environment.

## Dataset

The database was initially populated with:

| Record type | Count |
|---|---:|
| Root comments | 100,000 |
| Replies | 900,000 |
| Total comments | 1,000,000 |

Historical data was generated using set-based SQL inserts.

Database seeding took 32.49 seconds.

The historical data seeding speed is not an API throughput measurement.

The dataset uses synthetic user names representing 100,000 possible
users. It does not simulate 100,000 simultaneously connected clients.

## Workload

| Scenario | Reads/sec | Writes/sec | Duration |
|---|---:|---:|---:|
| Read | 30 | 0 | 120 seconds |
| Write | 0 | 15 | 120 seconds |
| Mixed | 20 | 15 | 120 seconds |
| Peak | 30 | 30 | 60 seconds |

The k6 constant-arrival-rate executor was used to generate
a controlled request arrival rate.

Read operations use GraphQL with representative comment projections,
sorting and pagination.

Write operations use the actual REST comment creation endpoint.

Each write receives a unique, temporary CAPTCHA challenge prepared
in the isolated Redis instance. The application still performs
its normal server-side validation and one-time challenge consumption.

No CAPTCHA bypass endpoint or production application modification
was introduced.

## Acceptance Criteria

- HTTP error rate: 0%.
- Functional checks: 100% successful.
- Dropped iterations: 0.
- P95 response time: below 1,000 ms.
- P99 response time: below 2,000 ms.

These thresholds are project-defined performance acceptance criteria.

## Results

### Successful Runs

| Scenario | Requests | Actual RPS | Average | P95 | P99 |
|---|---:|---:|---:|---:|---:|
| Write | 1,800 | 15.00 | 19.61 ms | 41.85 ms | 67.54 ms |
| Read | 3,601 | 30.00 | 24.73 ms | 25.25 ms | 816.88 ms |
| Mixed | 4,202 | 35.01 | 16.66 ms | 28.70 ms | 38.61 ms |
| Peak | 3,600 | 60.00 | 21.00 ms | 41.88 ms | 61.84 ms |

All four measured scenarios passed the acceptance criteria.

- Total successful HTTP requests: 13,203.
- HTTP error rate: 0%.
- Functional checks: 100%.
- Dropped iterations: 0.

### Mixed and Peak Operation Breakdown

| Scenario | Operation | Average | P95 | P99 |
|---|---|---:|---:|---:|
| Mixed | GraphQL read | 18.35 ms | 30.83 ms | 41.34 ms |
| Mixed | Comment write | 14.41 ms | 24.40 ms | 32.35 ms |
| Peak | GraphQL read | 24.42 ms | 47.81 ms | 64.43 ms |
| Peak | Comment write | 17.58 ms | 33.52 ms | 52.32 ms |

### Initial Write Run

The initial 10-second write test did not pass all thresholds.

| Metric | Initial run | Warmed run |
|---|---:|---:|
| Throughput | 13.46 RPS | 15.00 RPS |
| Average response time | 412.68 ms | 19.61 ms |
| P95 | 2,550 ms | 41.85 ms |
| P99 | 2,920 ms | 67.54 ms |
| Dropped iterations | 16 | 0 |
| HTTP errors | 0% | 0% |

The initial latency pattern suggests cold-start effects.

The exact cause of the initial latency was not individually profiled.
The number of preallocated k6 virtual users was increased before
subsequent runs. Performance thresholds remained unchanged.

The elevated P99 observed in the read-only run may also be associated
with initial query execution and cache warm-up. This was not
independently verified.

## Data Integrity and Event Delivery

All newly submitted comments were created through the actual REST API.

| Metric | Result |
|---|---:|
| Final database comments | 1,005,536 |
| Root comments | 105,536 |
| Replies | 900,000 |
| Newly created comments | 5,536 |
| Outbox events | 5,536 |
| Processed outbox events | 5,536 |
| Pending events | 0 |
| Failed events | 0 |
| Total retries | 0 |
| Average outbox delivery lag | 532.89 ms |
| Maximum outbox delivery lag | 2,437 ms |
| RabbitMQ ready messages after completion | 0 |
| RabbitMQ unacknowledged messages | 0 |
| Active notification consumers | 1 |

These totals include the initial write run.

The database and outbox counts were consistent.
No missing events or remaining queue messages were observed.

## Resource Consumption

Docker resource usage was sampled during the read, mixed and peak runs.

| Container | Maximum sampled CPU | Maximum sampled memory |
|---|---:|---:|
| API | 65.89% | 231.6 MiB |
| Worker | 20.49% | 107.9 MiB |
| Redis | 4.56% | 17.98 MiB |
| RustFS | 1.23% | 42.01 MiB |
| SQL Server | 131.77% | 1.479 GiB |
| RabbitMQ | 343.23% | 195.8 MiB |
| k6 | 23.18% | 86.02 MiB |

Docker CPU percentages may exceed 100% when multiple CPU cores are used.

The values represent sampled maxima, rather than guaranteed absolute
resource consumption peaks.

## Scalability Architecture

The following architectural decisions support the required workload:

- CQRS separates comment submission from read queries.
- SQL Server indexes support sorting and efficient parent-child retrieval.
- Offset pagination is used for root comments, with cursor pagination
  for nested replies.
- Redis cache-aside reduces repeated database reads.
- Generation-based cache invalidation keeps cached read models consistent
  with comment mutations.
- The transactional outbox makes comment creation and event persistence atomic.
- RabbitMQ decouples event processing and real-time notification delivery.
- Background attachment processing keeps image transformations outside
  the synchronous HTTP request path.
- S3-compatible storage separates attachment content from relational metadata.
- SignalR reduces the need for periodic client polling.
- GraphQL provides explicit read projections and request complexity limits.

Further scale-out would require coordinated distributed rate limiting,
a SignalR scale-out strategy, and appropriate event fan-out semantics.

Larger production deployments should also address SQL Server capacity,
outbox retention, storage growth, monitoring, high availability,
and failure recovery.

Those multi-instance and high-availability configurations were not
part of the measured deployment.

## Capacity Assessment

The required average submission rate is:

    1,000,000 / 86,400 = 11.57 comments per second

The successful steady write scenario achieved 15 comments per second.

    15 * 86,400 = 1,296,000 comments per day

The successful peak scenario achieved 30 comment writes per second
while simultaneously processing 30 GraphQL reads per second.

    30 * 86,400 = 2,592,000 comments per day

These figures extrapolate measured short-duration throughput.
They are not the results of a 24-hour endurance test.

The tested application meets the target average submission rate
within the measured workload and test environment.

## Reproducing the Tests

Requirements:

- Docker with Docker Compose.
- PowerShell.
- Approximately 8 GB of memory available to Docker.

Run the commands from the repository root.

Stop the regular development environment if necessary to free resources:

    docker compose -f docker-compose.yml -f docker-compose.dev.yml stop

Configure the isolated load environment:

    $loadCompose = @(
        "--project-name", "dzen-comments-load",
        "-f", "docker-compose.yml",
        "-f", "docker-compose.loadtest.yml"
    )

Start RabbitMQ and the backend services:

    docker compose @loadCompose up -d --wait rabbitmq
    docker compose @loadCompose up -d --build api worker

Run the connectivity test:

    docker compose @loadCompose run --rm --no-deps k6 run /scripts/smoke.js

Seed an empty load-test database:

    Get-Content "tests/load/seed-data.sql" -Raw |
        docker compose @loadCompose exec -T sqlserver bash -c `
        'export SQLCMDPASSWORD=$MSSQL_SA_PASSWORD; exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d CommentsDb'

Invalidate the load-test comment cache generation:

    docker compose @loadCompose exec -T redis redis-cli DEL comments:cache:v1:generation

Run the load scenarios:

    .\tests\load\run.ps1 -Scenario write -DurationSeconds 120
    .\tests\load\run.ps1 -Scenario read -DurationSeconds 120
    .\tests\load\run.ps1 -Scenario mixed -DurationSeconds 120
    .\tests\load\run.ps1 -Scenario peak -DurationSeconds 60

Reports are saved in `tests/load/results`.

Stop the isolated environment when finished:

    docker compose @loadCompose stop

The load-test volumes are preserved.

## Limitations

- The tests were executed on a single local Docker host.
- No 24-hour endurance test was performed.
- The load generator accessed the internal backend API directly.
- Nginx, public network latency and browser rendering were not benchmarked.
- Rate limits were increased only in the isolated load-test environment.
- CAPTCHA rendering and human CAPTCHA interaction were not load tested.
- Attachment upload and image processing were not part of this workload.
- SignalR delivery to a large number of concurrent browser clients was not measured.
- Historical data was synthetic.

## Evidence

The `results` directory contains extracts from the original k6 reports,
including the initial unsuccessful write run.
