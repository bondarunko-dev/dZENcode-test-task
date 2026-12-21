# Requirements Coverage

This document maps the original comments SPA test assignment
to the implemented application capabilities.

## 1. Mandatory Technologies

| Requirement | Implementation | Status |
| --- | --- | --- |
| Object-oriented programming | C# domain entities, application services and interfaces | Implemented |
| Relational database | Microsoft SQL Server 2022 | Implemented |
| .NET | .NET 11 | Implemented |
| Entity Framework | Entity Framework Core | Implemented |
| Frontend framework | React and TypeScript | Implemented |
| Git | Feature branches, commits and merges | Implemented |
| Docker | Docker Compose environment | Implemented |

## 2. Comment Form

| Requirement | Implementation | Status |
| --- | --- | --- |
| Required user name | Client-side and server-side validation | Implemented |
| Latin letters and digits in user name | Input validation | Implemented |
| Required email | Email validation | Implemented |
| Optional home page | HTTP and HTTPS URL validation | Implemented |
| Required CAPTCHA | Redis-backed image CAPTCHA | Implemented |
| Required comment text | Client-side and server-side validation | Implemented |
| Restricted HTML markup | XHTML whitelist validation | Implemented |
| Persist comments and user data | SQL Server and Entity Framework Core | Implemented |

## 3. Comments Page

| Requirement | Implementation | Status |
| --- | --- | --- |
| Nested comments | Self-referencing comment hierarchy | Implemented |
| Cascading display | Expandable comment threads | Implemented |
| Root comments displayed as a table | React comments table | Implemented |
| Sort by user name | Ascending and descending ordering | Implemented |
| Sort by email | Ascending and descending ordering | Implemented |
| Sort by creation date | Ascending and descending ordering | Implemented |
| 25 root comments per page | Server-side pagination | Implemented |
| Default LIFO ordering | Creation date descending | Implemented |
| Responsive CSS design | Responsive React interface | Implemented |
| XSS protection | Restricted XHTML and safe rendering | Implemented |
| SQL injection protection | Entity Framework Core query handlers | Implemented |

## 4. File Attachments

| Requirement | Implementation | Status |
| --- | --- | --- |
| Image attachments | JPG, PNG and GIF support | Implemented |
| Text file attachments | TXT support | Implemented |
| Proportional image resizing | Magick.NET processing | Implemented |
| Maximum processed image dimensions | 320 x 240 pixels | Implemented |
| Maximum text file size | 100 KiB | Implemented |
| Visual file viewing effects | Image lightbox | Implemented |

Additional safeguards include upload size validation,
image dimension limits, image decoding restrictions
and bounded processing retries.

## 5. XHTML and AJAX

| Requirement | Implementation | Status |
| --- | --- | --- |
| Support anchor markup | Restricted link markup | Implemented |
| Support code markup | XHTML whitelist | Implemented |
| Support italic markup | XHTML whitelist | Implemented |
| Support strong markup | XHTML whitelist | Implemented |
| Validate tag closing | XHTML validation | Implemented |
| Server-side validation | Application validators | Implemented |
| Client-side validation | TypeScript validators | Implemented |
| Preview without page reload | React comment preview component | Implemented |
| Formatting toolbar | React toolbar and link dialog | Implemented |
| Submit without page reload | Asynchronous HTTP requests | Implemented |

## 6. Delivery Requirements

| Requirement | Implementation | Status |
| --- | --- | --- |
| Docker packaging | Complete application environment | Implemented |
| Git repository | Repository with feature branch history | Implemented |
| README documentation | Startup and feature documentation | Implemented |
| MySQL Workbench schema | Importable model and SQL script | Implemented |
| Clean repository startup | Isolated Docker Compose deployment | Verified |
| Public hosting or VDS | External deployment | Pending |

The default Docker environment was successfully started
from a clean repository clone.

Database migrations and storage initialization completed
successfully without a pre-existing database.

See [database documentation](../database/README.md).

## 7. Junior+ Requirements

| Requirement | Implementation | Status |
| --- | --- | --- |
| Queue | Background workloads and RabbitMQ queue | Implemented |
| Cache | Redis cache-aside | Implemented |
| Events | Domain events and integration events | Implemented |
| WebSocket | SignalR real-time communication | Implemented |

## 8. Middle Requirements

| Requirement | Implementation | Status |
| --- | --- | --- |
| Graph | GraphQL query API | Implemented |
| Message broker | RabbitMQ | Implemented |
| NoSQL | Redis | Implemented |
| Cloud | S3-compatible storage abstraction with RustFS | Partial |

RustFS allows local execution without a paid cloud account.

The storage implementation uses the S3 API and is designed
to support configurable S3-compatible endpoints.

A deployment against a real cloud service has not yet
been verified.

## 9. Middle+ Requirements

Target workload described by the assignment:

- 1,000,000 messages
- 100,000 users within a 24-hour period
- Architecture supporting the stated workload
- Reproducible load testing

Architectural measures:

- SQL Server indexing
- Paginated comment queries
- On-demand loading of nested replies
- Redis cache-aside
- Asynchronous attachment processing
- S3-compatible object storage
- Transactional outbox
- RabbitMQ event delivery

### Measured Performance

The initial test database contained 1,000,000 comments,
including 100,000 root comments and 900,000 replies.

| Scenario | Target request rate | Result |
| --- | ---: | --- |
| Write | 15/s | Passed |
| Read | 30/s | Passed |
| Mixed | 35/s | Passed |
| Peak | 60/s | Passed |

All four warmed-up scenarios passed their thresholds,
with no HTTP failures or dropped iterations.

The initial cold write scenario did not pass its
latency and dropped-iteration thresholds.

This initial result is retained in the performance report.

At the final verification point, all 5,536 generated
outbox events had been processed.

The results demonstrate measured local throughput
against a million-comment dataset.

They do not establish a completed 24-hour endurance test,
100,000 concurrent users or production-level availability.

See [performance methodology and results](../performance/README.md).

## 10. Additional Engineering Measures

Beyond the explicitly requested functionality, the project includes:

- Clean Architecture separation
- CQRS-style application handlers
- Database migrations
- Database constraints and concurrency control
- Transactional outbox
- Background processing retries
- Single-use CAPTCHA challenges
- Request rate limiting
- Health checks
- Automated unit and integration tests
- Reproducible performance scenarios

## 11. Verification Resources

- [Project README](../../README.md)
- [Architecture](../architecture/README.md)
- [Database design](../database/README.md)
- [MySQL Workbench model](../database/schema.mwb)
- [Performance report](../performance/README.md)
- [QA checklist](../qa/README.md)

Implementation status describes available functionality.

It does not imply independent QA certification
or production readiness.
