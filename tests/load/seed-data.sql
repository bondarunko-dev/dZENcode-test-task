SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Comments)
    THROW 50001, 'Load test database must be empty before seeding.', 1;

DECLARE @RootCount INT = 100000;

INSERT INTO dbo.Comments
(
    ParentCommentId,
    UserName,
    Email,
    HomePage,
    Text,
    CreatedAt
)
SELECT
    NULL,
    CONCAT('LoadUser', value),
    CONCAT('loaduser', value, '@example.test'),
    NULL,
    N'Historical load test comment',
    DATEADD(
        SECOND,
        value,
        CAST('2025-01-01T00:00:00' AS datetime2(7)))
FROM GENERATE_SERIES(1, @RootCount);

PRINT 'Root comments inserted.';

DECLARE @Round INT = 1;

WHILE @Round <= 9
BEGIN
    INSERT INTO dbo.Comments
    (
        ParentCommentId,
        UserName,
        Email,
        HomePage,
        Text,
        CreatedAt
    )
    SELECT
        root.Id,
        CONCAT('LoadUser', (root.Id + @Round) % @RootCount + 1),
        CONCAT(
            'loaduser',
            (root.Id + @Round) % @RootCount + 1,
            '@example.test'),
        NULL,
        N'Historical reply for load testing',
        DATEADD(SECOND, @Round, root.CreatedAt)
    FROM dbo.Comments AS root
    WHERE root.ParentCommentId IS NULL;

    PRINT CONCAT('Reply batch completed: ', @Round);

    SET @Round += 1;
END;

SELECT
    COUNT_BIG(*) AS TotalComments,
    COUNT_BIG(CASE WHEN ParentCommentId IS NULL THEN 1 END)
        AS RootComments,
    COUNT_BIG(CASE WHEN ParentCommentId IS NOT NULL THEN 1 END)
        AS Replies
FROM dbo.Comments;
GO
