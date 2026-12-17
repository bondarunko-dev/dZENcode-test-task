# Database Architecture

## 1. Overview

The Comments application uses Microsoft SQL Server 2022
as its primary relational database.

The persistence layer is implemented using Entity Framework Core
and follows a code-first migration approach.

### Technology Stack

| Component | Technology |
|---|---|
| Database | Microsoft SQL Server 2022 |
| ORM | Entity Framework Core 11 |
| Database Provider | EF Core SQL Server |
| Schema Management | EF Core Migrations |
| Database Initialization | Comments.Migrator |
| Integration Testing | xUnit, Testcontainers, Respawn |
| Logical Modeling | MySQL Workbench |
| Database Diagrams | Mermaid |

## 2. Database Documentation

| File | Description |
|---|---|
| [schema.sql](schema.sql) | Authoritative SQL Server migration script |
| [schema.mmd](schema.mmd) | Mermaid entity relationship diagram |
| [schema.mwb](schema.mwb) | Native MySQL Workbench model |
| [mysql-workbench.sql](mysql-workbench.sql) | MySQL-compatible logical schema |
| [indexes.md](indexes.md) | Index strategy and performance considerations |

The EF Core model and migrations define the actual application schema.

The MySQL Workbench model is provided for visualization
and is not used at runtime.

## 3. Entity Relationship Diagram

```mermaid
erDiagram
    Comments {
        bigint Id PK
        bigint ParentCommentId FK
        nvarchar_100 UserName
        nvarchar_255 Email
        nvarchar_2048 HomePage
        nvarchar_max Text
        datetime2_7 CreatedAt
    }

    Attachments {
        bigint Id PK
        bigint CommentId FK,UK
        nvarchar_255 FileName
        varchar_100 ContentType
        nvarchar_1024 OriginalObjectKey
        nvarchar_1024 ProcessedObjectKey
        bigint OriginalSize
        bigint ProcessedSize
        tinyint Status
        int ProcessingAttempts
        datetime2_7 NextAttemptAt
        datetime2_7 ProcessingStartedAt
        datetime2_7 ProcessedAt
        nvarchar_2000 ErrorMessage
        rowversion RowVersion
        datetime2_7 CreatedAt
    }

    OutboxMessages {
        uniqueidentifier Id PK
        bigint SequenceNumber UK
        varchar_255 Type
        nvarchar_max Payload
        datetime2_7 CreatedAt
        datetime2_7 ProcessedAt
        int RetryCount
        datetime2_7 NextAttemptAt
        nvarchar_2000 ErrorMessage
        datetime2_7 FailedAt
        rowversion RowVersion
    }

    Comments |o..o{ Comments : "parent of"
    Comments ||..o| Attachments : "has"
```

## 4. Database Statistics

| Metric | Count |
|---|---:|
| Application tables | 3 |
| Application columns | 34 |
| Primary keys | 3 |
| Foreign keys | 2 |
| CHECK constraints | 23 |
| DEFAULT constraints | 4 |
| Clustered indexes | 3 |
| Nonclustered indexes | 10 |
| Filtered indexes | 6 |
| Total indexes | 13 |
| Identity columns | 3 |
| RowVersion columns | 2 |

Filtered indexes are included in the nonclustered index count.

The EF Core migration history table is excluded.

## 5. Comments

The Comments table stores root comments and nested replies.

### Design Decisions

- BIGINT IDENTITY primary key.
- Nullable self-referencing ParentCommentId.
- No fixed nesting depth at the schema level.
- Unicode support for user-generated content.
- UTC creation timestamps.
- Non-cascading foreign key deletion.
- Deterministic sorting using the primary key as a tie-breaker.

A root comment has no parent.

A nested comment references an existing parent comment.

The database prevents direct self-references.
Prevention of longer cycles depends on application behavior
and the immutability of parent relationships.

### Planned Query Strategy

- Root comments: offset-based pagination.
- Default ordering: newest first.
- Root page size: 25.
- Sorting by user name, email or creation date.
- Nested replies: keyset pagination.
- Incremental loading of comment branches.

The query implementation and performance validation
are part of subsequent application development stages.

## 6. Attachments

The Attachments table stores file metadata and processing state.

Binary file content is intended to be stored in
S3-compatible object storage rather than SQL Server.

The unique CommentId index enforces a maximum
of one attachment per comment.

### Attachment States

| Value | State | Description |
|---:|---|---|
| 0 | Pending | Waiting for processing |
| 1 | Processing | Processing has started |
| 2 | Ready | Processing completed successfully |
| 3 | Failed | Permanent processing failure |
| 4 | RetryableFailed | Waiting for another attempt |

### State Transitions

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Processing
    Processing --> Ready
    Processing --> Failed
    Processing --> RetryableFailed
    RetryableFailed --> Pending : Retry
    Processing --> Pending : Recovery
```

Database CHECK constraints enforce consistency between
attachment status, processing timestamps, processed file
metadata and error information.

ProcessingAttempts and NextAttemptAt support durable retries.

ProcessingStartedAt supports recovery of abandoned operations.

Retry scheduling, recovery policies and object storage
integration will be implemented in subsequent stages.

## 7. Transactional Outbox

The OutboxMessages table provides persistent storage
for integration events.

### Design Decisions

- GUID event identifier.
- Sequential BIGINT clustering key.
- Versioned event type.
- JSON object payload.
- Persistent retry information.
- Optimistic concurrency token.
- Filtered indexes for pending and processed events.

An outbox message is pending when both ProcessedAt
and FailedAt are NULL.

### Planned Transaction Flow

```mermaid
flowchart TD
    A[Begin SQL transaction] --> B[Save business entities]
    B --> C[Obtain generated identifiers]
    C --> D[Register and map domain events]
    D --> E[Save outbox messages]
    E --> F[Commit transaction]
    F --> G[Background publisher]
    G --> H[Message broker]
```

Business entities and outbox messages must be committed
within the same SQL Server transaction.

Integration tests validate atomic persistence and rollback.

The application-level transaction orchestration, event mapping
and background publisher are not yet implemented.

### Delivery Guarantees

The intended delivery model is at-least-once.

Consumers must support idempotent processing.

The outbox does not guarantee exactly-once delivery
or global event ordering.

SequenceNumber is not a transaction commit sequence.

## 8. Optimistic Concurrency

Attachments and OutboxMessages use SQL Server ROWVERSION.

Entity Framework Core uses this value to detect
conflicting updates and deletes.

Concurrency conflicts are reported through
DbUpdateConcurrencyException.

ROWVERSION is a database-generated binary concurrency token,
not a date or time value.

Additional coordination is required for concurrent workers
and external side effects such as object storage operations.

## 9. Date and Time Handling

All application timestamps are intended to be stored in UTC.

SQL Server uses DATETIME2(7) for timestamp columns.

Entity Framework Core applies a UTC value converter:

- Non-UTC DateTime values are rejected during persistence.
- Retrieved DateTime values are marked as UTC.
- Nullable timestamps preserve NULL values.

The domain receives explicit UTC timestamps.

The application layer provides TimeProvider for
testable time-dependent operations.

SQL Server DATETIME2 does not store time zone information.
Direct SQL writes must follow the same UTC convention.

## 10. Database Configuration

The following configuration was verified in the local
SQL Server environment:

| Setting | Value |
|---|---|
| SQL Server edition | Developer |
| Compatibility level | 160 |
| Collation | SQL_Latin1_General_CP1_CI_AS |
| Recovery model | SIMPLE |
| READ_COMMITTED_SNAPSHOT | ON |
| ALLOW_SNAPSHOT_ISOLATION | OFF |

READ_COMMITTED_SNAPSHOT provides statement-level
row-versioned reads under READ COMMITTED isolation.

The SIMPLE recovery model is configured explicitly
for local development and QA.

Production recovery and backup policies must be
defined separately according to operational requirements.

SQL Server Developer Edition is intended for
development and testing, not production workloads.

## 11. Database Initialization

Database initialization is handled by Comments.Migrator.

The migrator:

1. Connects to SQL Server.
2. Applies pending EF Core migrations.
3. Verifies database connectivity.
4. Applies configured recovery model settings.
5. Exits with a success or failure code.

Docker Compose starts the API and Worker after
successful database initialization.

### Start the QA Environment

From the repository root:

```shell
docker compose up -d --build
```

### Start the Local Development Environment

```shell
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

The development override exposes SQL Server
on the local loopback interface.

| Connection Setting | Value |
|---|---|
| Server | 127.0.0.1,1434 |
| Database | CommentsDb |
| Authentication | SQL Server Authentication |
| Password configuration | Environment variable or local default |

Local development and QA credentials must not be
used for production deployments.

## 12. Database Migrations

The migration files are located in:

    backend/src/Comments.Infrastructure/Persistence/Migrations

To restore repository-local .NET tools:

```shell
dotnet tool restore
```

To generate the SQL Server schema script:

```powershell
dotnet ef migrations script 0 `
    --project backend/src/Comments.Infrastructure `
    --startup-project backend/src/Comments.Api `
    --context CommentsDbContext `
    --configuration Release `
    --idempotent `
    --output docs/database/schema.sql
```

The generated script must be updated whenever
the database migrations change.

## 13. Testing

The persistence layer is tested against a real
SQL Server instance using Testcontainers.

A shared SQL Server container is used for integration tests.

Respawn resets application tables between tests
while preserving EF Core migration history.

### Verified Test Results

| Test Category | Passed |
|---|---:|
| Domain unit tests | 84 |
| SQL Server integration tests | 60 |
| Total | 144 |

All 144 tests passed in the final Release test run.

### Integration Test Execution Time

| Test Category | Duration |
|---|---:|
| Domain unit tests | 0.9219 seconds |
| SQL Server integration tests | 12.9326 seconds |

Execution times depend on hardware and Docker configuration.

### Integration Test Categories

| Category | Test Cases |
|---|---:|
| Comment persistence | 5 |
| Nested comments | 6 |
| Attachment persistence | 9 |
| Database constraints | 11 |
| UTC date and time handling | 7 |
| Optimistic concurrency | 6 |
| Outbox persistence | 10 |
| Transactions and rollback | 6 |
| Total | 60 |

Run the complete test suite:

```shell
dotnet test backend/Comments.slnx --configuration Release
```

Docker must be running for integration tests.

Passing tests do not imply complete code coverage
or verified production-scale performance.

## 14. MySQL Workbench Compatibility

The MySQL Workbench model is a logical representation
of the SQL Server application schema.

To inspect the model, open schema.mwb in MySQL Workbench 8.0.

Alternatively, import mysql-workbench.sql using:

    File > Import > Reverse Engineer MySQL Create Script

A running MySQL Server is not required.

The logical model differs from SQL Server in:

- Timestamp precision.
- ROWVERSION behavior.
- GUID representation.
- Filtered indexes.
- Included index columns.
- Clustered index behavior.
- Certain CHECK constraints and default values.

The SQL Server migration script remains authoritative.

The MySQL Workbench model is intended for documentation
and is not a supported runtime database schema.

## 15. Scalability and Performance

The database design anticipates:

- One million stored comments.
- Nested comment hierarchies.
- Concurrent application requests.
- Asynchronous attachment processing.
- Background integration event publishing.

The index strategy is documented in [indexes.md](indexes.md).

Actual scalability must be demonstrated through
representative datasets, execution plans and load testing.

No production-scale performance results are claimed
at the current development stage.

## 16. Current Implementation Status

### Implemented and Verified

- Domain entities and domain events.
- EF Core persistence model.
- SQL Server schema and migrations.
- Database constraints and indexes.
- UTC persistence conversion.
- Optimistic concurrency persistence.
- Outbox persistence.
- Transaction and rollback behavior.
- Docker-based database initialization.
- Domain and persistence test suite.

### Planned Application Features

- Comment application services and API.
- Pagination and sorting queries.
- CAPTCHA and input validation.
- Object storage integration.
- Attachment processing workers.
- RabbitMQ integration.
- Transactional outbox publisher.
- Redis caching.
- SignalR notifications.
- GraphQL queries.
- Performance and load testing.
