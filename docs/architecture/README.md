# Application Architecture

## 1. System Overview

The application is designed as a modular monolith with a
separate background worker and supporting infrastructure services.

This approach provides separation of responsibilities without
introducing unnecessary microservice complexity.

```mermaid
flowchart TD
    Browser["Browser"]
    Frontend["Nginx / React SPA"]
    API["ASP.NET Core API"]
    Worker["Background Worker"]
    SQL["SQL Server"]
    Redis["Redis"]
    Storage["RustFS / S3"]
    Rabbit["RabbitMQ"]
    Migrator["Database Migrator"]
    StorageInit["Storage Initializer"]

    Browser <-->|HTTP / WebSocket| Frontend
    Frontend <-->|REST / GraphQL / SignalR| API

    API <--> SQL
    API <--> Redis
    API <--> Storage

    Worker <--> SQL
    Worker <--> Storage
    Worker --> Rabbit

    Rabbit --> API

    Migrator --> SQL
    StorageInit --> Storage
```

## 2. Backend Layers

```mermaid
flowchart TD
    API["Comments.Api"]
    Worker["Comments.Worker"]
    Migrator["Comments.Migrator"]
    Infrastructure["Comments.Infrastructure"]
    Application["Comments.Application"]
    Domain["Comments.Domain"]

    API --> Application
    API --> Infrastructure
    Worker --> Application
    Worker --> Infrastructure
    Migrator --> Infrastructure
    Infrastructure --> Application
    Infrastructure --> Domain
    Application --> Domain
```

### Domain

Contains business entities, domain events and domain invariants.

The domain model is independent of persistence,
HTTP communication and infrastructure services.

### Application

Implements application use cases using CQRS-style
command and query handlers.

Defines abstractions for persistence, object storage,
CAPTCHA and integration messaging.

### Infrastructure

Implements application abstractions using:

- Entity Framework Core and SQL Server
- Redis
- RabbitMQ
- S3-compatible object storage
- Image processing libraries

### API

Provides REST endpoints, GraphQL queries,
SignalR communication and HTTP middleware.

### Worker

Executes background attachment processing
and transactional outbox delivery.

### Migrator

Applies database migrations and initializes the database
before the application starts.

## 3. Comment Creation

```mermaid
sequenceDiagram
    participant UI as React SPA
    participant API as API
    participant Redis
    participant SQL as SQL Server
    participant Worker
    participant Rabbit as RabbitMQ

    UI->>API: Request CAPTCHA
    API->>Redis: Store challenge with expiration
    API-->>UI: CAPTCHA challenge

    UI->>API: Submit comment and CAPTCHA
    API->>API: Validate input
    API->>Redis: Consume CAPTCHA challenge
    Redis-->>API: Verification data

    API->>SQL: Begin transaction
    API->>SQL: Insert comment
    API->>SQL: Insert outbox event
    API->>SQL: Commit transaction

    API-->>UI: HTTP 201

    Worker->>SQL: Read pending outbox events
    Worker->>Rabbit: Publish integration event
    Rabbit-->>Worker: Publisher confirmation
    Worker->>SQL: Mark event as processed

    Rabbit->>API: Deliver event
    API-->>UI: SignalR notification
```

Comment creation and outbox persistence are coordinated
through the database transaction.

RabbitMQ availability is not required for the database
transaction itself to complete.

Event delivery can be retried independently.

## 4. Comment Read Model

Root comments use offset-based pagination because the
requirements include numbered pages and total page counts.

Nested replies use cursor-based pagination.

This avoids loading entire comment trees into memory and
allows replies to be loaded on demand.

The query model supports:

- Sorting by user name, email and creation date
- Ascending and descending ordering
- Deterministic ordering using the comment identifier
- Projecting database results into application DTOs
- REST and GraphQL access to the same application use cases

GraphQL provides an additional query interface without
creating a separate persistence layer.

## 5. Database Design

SQL Server is the primary source of truth.

The main tables are:

- Comments
- Attachments
- OutboxMessages

Comments use a self-referencing foreign key.

Attachments are associated with individual comments.

Database constraints enforce entity relationships
and selected business invariants.

Indexes are designed around root comment sorting,
reply pagination, background processing and outbox delivery.

See the [database documentation](../database/README.md)
and [indexing strategy](../database/indexes.md).

## 6. Redis

Redis has two distinct responsibilities.

### CAPTCHA

CAPTCHA challenges have a limited lifetime.

Verification data is consumed atomically to prevent
challenge reuse.

Expired, incorrect or already consumed challenges
do not authorize comment submission.

### Comment Cache

Root comment pages are cached using the cache-aside pattern.

Cache keys include pagination, sorting and a generation identifier.

Changing the generation invalidates previous cached pages
without requiring a bulk scan and deletion of Redis keys.

Cached comment pages have a limited lifetime.

SQL Server remains the authoritative data source.

Comment reads can fall back to SQL Server when Redis
is unavailable. CAPTCHA verification requires Redis.

## 7. Attachment Processing

```mermaid
flowchart TD
    Upload["Attachment upload"]
    Validate["Validate file"]
    Store["Store original in S3"]
    Pending["Persist attachment: Pending"]
    Processing["Processing"]
    Ready["Ready"]
    Retry["RetryableFailed"]
    Failed["Failed"]
    Publish["Publish status event"]

    Upload --> Validate
    Validate --> Store
    Store --> Pending
    Pending --> Processing

    Processing --> Ready
    Processing --> Retry
    Processing --> Failed
    Retry --> Processing

    Ready --> Publish
    Failed --> Publish
```

Original files are stored outside the relational database.

The worker claims pending attachments and performs
background processing.

Images are resized to fit within 320 x 240 pixels.

The processing pipeline uses bounded retries and supports
recovery from interrupted processing.

Processed files are retrieved through the application API.

Object storage is not published as a public dependency
in the default deployment configuration.

## 8. Messaging and Transactional Outbox

Integration events are stored in the OutboxMessages table.

The background worker publishes pending events to RabbitMQ
and updates their delivery state.

RabbitMQ infrastructure includes:

- Topic exchange: comments.events
- Notification queue: comments.notifications

The notification consumer delivers application events
to connected SignalR clients.

Database persistence and message publication are separated
to avoid losing an event simply because the broker
is temporarily unavailable.

The design does not claim exactly-once delivery.

Consumers must account for possible duplicate delivery.

## 9. Real-Time Communication

SignalR delivers notifications about comment creation
and attachment status changes.

The frontend can refresh affected data without requiring
a full browser page reload.

The database and application query APIs remain
the authoritative sources of application state.

## 10. Security

The application implements multiple security controls:

- Server-side input validation
- User name and email validation
- HTTP and HTTPS home page URL validation
- Restricted XHTML formatting
- Safe rendering of supported comment markup
- Single-use CAPTCHA with expiration
- Request rate limiting
- Attachment type and size validation
- Image processing resource limits
- Restricted infrastructure network exposure
- Centralized exception handling

The default credentials are intended for local
development and QA only.

Public deployment requires deployment-specific credentials
and appropriate external network and TLS configuration.

## 11. Deployment

Docker Compose provides a reproducible environment.

The default configuration includes:

- Frontend
- API
- Worker
- SQL Server
- Redis
- RabbitMQ
- RustFS
- Database migrator
- Object storage initializer

The frontend is the external entry point.

Internal infrastructure services communicate through
Docker networks.

The development override exposes additional infrastructure
ports on the local machine.

Named Docker volumes preserve persistent data.

Liveness and readiness endpoints provide
application health information.

## 12. Performance and Scalability

The architecture separates interactive HTTP requests from
background attachment processing and event delivery.

Performance-related decisions include:

- Indexed database queries
- DTO projections
- Paginated root comments
- Cursor-based reply pagination
- Redis cache-aside
- Background attachment processing
- Asynchronous integration event delivery
- External object storage

Performance was measured using k6 against a database
initially populated with 1,000,000 comments.

The full methodology, results and limitations are available
in the [performance report](../performance/README.md).

The current implementation is a single-instance
Docker deployment.

The documented load tests are not proof of multi-node
high availability, exactly-once messaging or 24-hour
continuous operation.
