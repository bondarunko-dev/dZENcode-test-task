# Database Index Strategy

## Overview

The application uses Microsoft SQL Server 2022.

Indexes are designed around expected application access patterns:

- Root comment pagination and sorting.
- Nested comment retrieval.
- Attachment processing and retry scheduling.
- Transactional outbox publishing.
- Background maintenance.

## Index Summary

| Table | Clustered | Nonclustered | Filtered | Total |
|---|---:|---:|---:|---:|
| Comments | 1 | 3 | 2 | 4 |
| Attachments | 1 | 4 | 2 | 5 |
| OutboxMessages | 1 | 3 | 2 | 4 |
| Total | 3 | 10 | 6 | 13 |

Filtered indexes are included in the nonclustered index count.

The EF Core migration history table is excluded.

## Comments

### PK_Comments

- Type: unique clustered primary key.
- Key: Id.
- Purpose: efficient entity lookup and sequential identity-based inserts.

### IX_Comments_ParentCommentId_CreatedAt_Id

- Type: nonclustered.
- Keys: ParentCommentId, CreatedAt, Id.
- Purpose:
  - Retrieve root comments.
  - Retrieve direct replies.
  - Support chronological sorting.
  - Support keyset pagination for nested replies.
  - Support foreign key lookups.

The Id column provides deterministic ordering when timestamps are equal.

### IX_Comments_Root_UserName_Id

- Type: filtered nonclustered.
- Keys: UserName, Id.
- Included column: ParentCommentId.
- Filter: ParentCommentId IS NULL.
- Purpose: root comment sorting and pagination by user name.

### IX_Comments_Root_Email_Id

- Type: filtered nonclustered.
- Keys: Email, Id.
- Included column: ParentCommentId.
- Filter: ParentCommentId IS NULL.
- Purpose: root comment sorting and pagination by email.

Root-only filtered indexes avoid indexing nested replies
for access patterns that do not require them.

## Attachments

### PK_Attachments

- Type: unique clustered primary key.
- Key: Id.
- Purpose: efficient attachment lookup and sequential inserts.

### UX_Attachments_CommentId

- Type: unique nonclustered.
- Key: CommentId.
- Purpose:
  - Enforce at most one attachment per comment.
  - Support comment-to-attachment lookups.
  - Support foreign key lookups.

### IX_Attachments_Status_CreatedAt_Id

- Type: nonclustered.
- Keys: Status, CreatedAt, Id.
- Purpose:
  - Retrieve attachments by processing status.
  - Support ordered batch processing.
  - Support background maintenance.

### IX_Attachments_Processing_StartedAt_Id

- Type: filtered nonclustered.
- Keys: ProcessingStartedAt, Id.
- Included column: Status.
- Filter: Status = 1.
- Purpose: identify potentially abandoned processing operations.

### IX_Attachments_RetryableFailed_NextAttemptAt_Id

- Type: filtered nonclustered.
- Keys: NextAttemptAt, Id.
- Included column: Status.
- Filter: Status = 4.
- Purpose: efficiently retrieve attachments eligible for retry.

## OutboxMessages

### PK_OutboxMessages

- Type: unique nonclustered primary key.
- Key: Id.
- Purpose: enforce event identifier uniqueness and support event lookup.

### UX_OutboxMessages_SequenceNumber

- Type: unique clustered.
- Key: SequenceNumber.
- Purpose:
  - Provide a narrow sequential clustering key.
  - Reduce random clustered insert fragmentation.
  - Provide a deterministic ordering tie-breaker.

SequenceNumber does not guarantee transaction commit order
or distributed event delivery order.

### IX_OutboxMessages_Pending

- Type: filtered nonclustered.
- Keys: NextAttemptAt, CreatedAt, SequenceNumber.
- Included columns: ProcessedAt, FailedAt.
- Filter:
  - ProcessedAt IS NULL.
  - FailedAt IS NULL.
- Purpose: retrieve pending events eligible for publishing.

Expected query pattern:

    SELECT TOP (100) *
    FROM dbo.OutboxMessages
    WHERE ProcessedAt IS NULL
      AND FailedAt IS NULL
      AND NextAttemptAt <= SYSUTCDATETIME()
    ORDER BY NextAttemptAt, CreatedAt, SequenceNumber;

The filtered index excludes completed and permanently failed events.

### IX_OutboxMessages_ProcessedAt

- Type: filtered nonclustered.
- Key: ProcessedAt.
- Filter: ProcessedAt IS NOT NULL.
- Purpose: support retention-based cleanup of published events.

## Performance Considerations

### Pagination

Root comments use offset-based pagination with a page size of 25.

Nested replies are designed to use keyset pagination based on
CreatedAt and Id.

Large offsets may become expensive even when indexes are available.
Pagination performance must be evaluated using realistic data volumes.

### Filtered Indexes

Filtered indexes reduce index size when the indexed subset
is significantly smaller than the entire table.

They also reduce maintenance overhead for rows outside the filter.

Actual index selection depends on query predicates,
parameterization, statistics and the SQL Server optimizer.

### Write Overhead

Every additional index introduces storage and write-maintenance costs.

Indexes are limited to known application access patterns.
Large text and JSON payload columns are intentionally excluded
from secondary indexes.

### Concurrency

Attachments and OutboxMessages use SQL Server ROWVERSION
for optimistic concurrency control.

ROWVERSION is not a timestamp and does not guarantee
exclusive processing or exactly-once message delivery.

### Validation

The physical index definitions are generated from EF Core migrations.

Persistence and integration tests validate database constraints,
relationships, concurrency and transactional behavior.

Index usage and performance must additionally be verified using:

- Actual SQL Server execution plans.
- SET STATISTICS IO ON.
- SET STATISTICS TIME ON.
- Representative data distributions.
- Load tests with one million comments.
- Index usage and operational statistics.

No performance benchmark results are claimed at this stage.

## Source of Truth

The authoritative physical database schema is:

    docs/database/schema.sql

The MySQL Workbench model is provided for logical visualization only.
Its index definitions are not equivalent to SQL Server filtered
and clustered indexes.
