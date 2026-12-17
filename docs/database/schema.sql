IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Comments] (
        [Id] bigint NOT NULL IDENTITY,
        [ParentCommentId] bigint NULL,
        [UserName] nvarchar(100) NOT NULL,
        [Email] nvarchar(255) NOT NULL,
        [HomePage] nvarchar(2048) NULL,
        [Text] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2(7) NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Comments] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [CK_Comments_Email_NotEmpty] CHECK (LEN(TRIM([Email])) > 0),
        CONSTRAINT [CK_Comments_ParentCommentId] CHECK ([ParentCommentId] IS NULL OR [ParentCommentId] <> [Id]),
        CONSTRAINT [CK_Comments_Text_NotEmpty] CHECK (LEN(TRIM([Text])) > 0),
        CONSTRAINT [CK_Comments_UserName_NotEmpty] CHECK (LEN(TRIM([UserName])) > 0),
        CONSTRAINT [FK_Comments_Comments_ParentCommentId] FOREIGN KEY ([ParentCommentId]) REFERENCES [dbo].[Comments] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [SequenceNumber] bigint NOT NULL IDENTITY,
        [Type] varchar(255) NOT NULL,
        [Payload] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2(7) NOT NULL,
        [ProcessedAt] datetime2(7) NULL,
        [RetryCount] int NOT NULL DEFAULT 0,
        [NextAttemptAt] datetime2(7) NOT NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [FailedAt] datetime2(7) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY NONCLUSTERED ([Id]),
        CONSTRAINT [CK_OutboxMessages_FailedAt] CHECK ([FailedAt] IS NULL OR [FailedAt] >= [CreatedAt]),
        CONSTRAINT [CK_OutboxMessages_Id] CHECK ([Id] <> '00000000-0000-0000-0000-000000000000'),
        CONSTRAINT [CK_OutboxMessages_NextAttemptAt] CHECK ([NextAttemptAt] >= [CreatedAt]),
        CONSTRAINT [CK_OutboxMessages_Payload] CHECK (ISJSON([Payload], OBJECT) = 1),
        CONSTRAINT [CK_OutboxMessages_ProcessedAt] CHECK ([ProcessedAt] IS NULL OR [ProcessedAt] >= [CreatedAt]),
        CONSTRAINT [CK_OutboxMessages_RetryCount] CHECK ([RetryCount] >= 0),
        CONSTRAINT [CK_OutboxMessages_State] CHECK ([ProcessedAt] IS NULL OR [FailedAt] IS NULL),
        CONSTRAINT [CK_OutboxMessages_Type_NotEmpty] CHECK (LEN(TRIM([Type])) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Attachments] (
        [Id] bigint NOT NULL IDENTITY,
        [CommentId] bigint NOT NULL,
        [FileName] nvarchar(255) NOT NULL,
        [ContentType] varchar(100) NOT NULL,
        [OriginalObjectKey] nvarchar(1024) NOT NULL,
        [ProcessedObjectKey] nvarchar(1024) NULL,
        [OriginalSize] bigint NOT NULL,
        [ProcessedSize] bigint NULL,
        [Status] tinyint NOT NULL,
        [ProcessingAttempts] int NOT NULL DEFAULT 0,
        [NextAttemptAt] datetime2(7) NULL,
        [ProcessingStartedAt] datetime2(7) NULL,
        [ProcessedAt] datetime2(7) NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2(7) NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Attachments] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [CK_Attachments_ContentType_NotEmpty] CHECK (LEN(TRIM([ContentType])) > 0),
        CONSTRAINT [CK_Attachments_ErrorMessage] CHECK (([Status] IN (3, 4) AND [ErrorMessage] IS NOT NULL AND LEN(TRIM([ErrorMessage])) > 0) OR ([Status] NOT IN (3, 4) AND [ErrorMessage] IS NULL)),
        CONSTRAINT [CK_Attachments_FileName_NotEmpty] CHECK (LEN(TRIM([FileName])) > 0),
        CONSTRAINT [CK_Attachments_NextAttemptAt] CHECK (([Status] = 4 AND [NextAttemptAt] IS NOT NULL) OR ([Status] <> 4 AND [NextAttemptAt] IS NULL)),
        CONSTRAINT [CK_Attachments_OriginalObjectKey_NotEmpty] CHECK (LEN(TRIM([OriginalObjectKey])) > 0),
        CONSTRAINT [CK_Attachments_OriginalSize] CHECK ([OriginalSize] > 0),
        CONSTRAINT [CK_Attachments_ProcessedData] CHECK (([Status] = 2 AND [ProcessedAt] IS NOT NULL AND [ProcessedObjectKey] IS NOT NULL AND [ProcessedSize] IS NOT NULL) OR ([Status] <> 2 AND [ProcessedAt] IS NULL AND [ProcessedObjectKey] IS NULL AND [ProcessedSize] IS NULL)),
        CONSTRAINT [CK_Attachments_ProcessedSize] CHECK ([ProcessedSize] IS NULL OR [ProcessedSize] > 0),
        CONSTRAINT [CK_Attachments_ProcessingAttempts] CHECK ([ProcessingAttempts] >= 0),
        CONSTRAINT [CK_Attachments_ProcessingStartedAt] CHECK (([Status] = 1 AND [ProcessingStartedAt] IS NOT NULL) OR ([Status] <> 1 AND [ProcessingStartedAt] IS NULL)),
        CONSTRAINT [CK_Attachments_Status] CHECK ([Status] IN (0, 1, 2, 3, 4)),
        CONSTRAINT [FK_Attachments_Comments_CommentId] FOREIGN KEY ([CommentId]) REFERENCES [dbo].[Comments] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Attachments_Processing_StartedAt_Id] ON [dbo].[Attachments] ([ProcessingStartedAt], [Id]) INCLUDE ([Status]) WHERE [Status] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Attachments_RetryableFailed_NextAttemptAt_Id] ON [dbo].[Attachments] ([NextAttemptAt], [Id]) INCLUDE ([Status]) WHERE [Status] = 4');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Attachments_Status_CreatedAt_Id] ON [dbo].[Attachments] ([Status], [CreatedAt], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Attachments_CommentId] ON [dbo].[Attachments] ([CommentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Comments_ParentCommentId_CreatedAt_Id] ON [dbo].[Comments] ([ParentCommentId], [CreatedAt], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Comments_Root_Email_Id] ON [dbo].[Comments] ([Email], [Id]) INCLUDE ([ParentCommentId]) WHERE [ParentCommentId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Comments_Root_UserName_Id] ON [dbo].[Comments] ([UserName], [Id]) INCLUDE ([ParentCommentId]) WHERE [ParentCommentId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Pending] ON [dbo].[OutboxMessages] ([NextAttemptAt], [CreatedAt], [SequenceNumber]) INCLUDE ([ProcessedAt], [FailedAt]) WHERE [ProcessedAt] IS NULL AND [FailedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_ProcessedAt] ON [dbo].[OutboxMessages] ([ProcessedAt]) WHERE [ProcessedAt] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    CREATE UNIQUE CLUSTERED INDEX [UX_OutboxMessages_SequenceNumber] ON [dbo].[OutboxMessages] ([SequenceNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216153525_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216153525_InitialCreate', N'11.0.1');
END;

COMMIT;
GO
