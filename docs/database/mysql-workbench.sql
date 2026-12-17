-- Comments Application
-- MySQL Workbench compatible logical database model.
--
-- Target: MySQL 8.0.16+
-- Authoritative physical schema: schema.sql (SQL Server).
--
-- This model is provided for visualization and documentation.
-- It is not used by the application at runtime.

CREATE SCHEMA IF NOT EXISTS `CommentsDb`
    DEFAULT CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE `CommentsDb`;

-- ============================================================
-- Comments
-- ============================================================

CREATE TABLE `Comments` (
    `Id` BIGINT NOT NULL AUTO_INCREMENT,
    `ParentCommentId` BIGINT NULL,
    `UserName` VARCHAR(100) NOT NULL,
    `Email` VARCHAR(255) NOT NULL,
    `HomePage` VARCHAR(2048) NULL,
    `Text` LONGTEXT NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,

    CONSTRAINT `PK_Comments`
        PRIMARY KEY (`Id`),

    CONSTRAINT `FK_Comments_Comments_ParentCommentId`
        FOREIGN KEY (`ParentCommentId`)
        REFERENCES `Comments` (`Id`)
        ON DELETE NO ACTION
        ON UPDATE NO ACTION,

    CONSTRAINT `CK_Comments_UserName_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`UserName`)) > 0),

    CONSTRAINT `CK_Comments_Email_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`Email`)) > 0),

    CONSTRAINT `CK_Comments_Text_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`Text`)) > 0),

    INDEX `IX_Comments_ParentCommentId_CreatedAt_Id`
        (`ParentCommentId`, `CreatedAt`, `Id`),

    INDEX `IX_Comments_Root_UserName_Id`
        (`ParentCommentId`, `UserName`, `Id`),

    INDEX `IX_Comments_Root_Email_Id`
        (`ParentCommentId`, `Email`, `Id`)

) ENGINE = InnoDB;

-- ============================================================
-- Attachments
-- ============================================================

CREATE TABLE `Attachments` (
    `Id` BIGINT NOT NULL AUTO_INCREMENT,
    `CommentId` BIGINT NOT NULL,
    `FileName` VARCHAR(255) NOT NULL,
    `ContentType` VARCHAR(100) NOT NULL,
    `OriginalObjectKey` VARCHAR(1024) NOT NULL,
    `ProcessedObjectKey` VARCHAR(1024) NULL,
    `OriginalSize` BIGINT NOT NULL,
    `ProcessedSize` BIGINT NULL,
    `Status` TINYINT UNSIGNED NOT NULL,
    `ProcessingAttempts` INT NOT NULL DEFAULT 0,
    `NextAttemptAt` DATETIME(6) NULL,
    `ProcessingStartedAt` DATETIME(6) NULL,
    `ProcessedAt` DATETIME(6) NULL,
    `ErrorMessage` VARCHAR(2000) NULL,
    `RowVersion` BINARY(8) NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,

    CONSTRAINT `PK_Attachments`
        PRIMARY KEY (`Id`),

    CONSTRAINT `FK_Attachments_Comments_CommentId`
        FOREIGN KEY (`CommentId`)
        REFERENCES `Comments` (`Id`)
        ON DELETE NO ACTION
        ON UPDATE NO ACTION,

    CONSTRAINT `CK_Attachments_FileName_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`FileName`)) > 0),

    CONSTRAINT `CK_Attachments_ContentType_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`ContentType`)) > 0),

    CONSTRAINT `CK_Attachments_OriginalObjectKey_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`OriginalObjectKey`)) > 0),

    CONSTRAINT `CK_Attachments_OriginalSize`
        CHECK (`OriginalSize` > 0),

    CONSTRAINT `CK_Attachments_ProcessedSize`
        CHECK (`ProcessedSize` IS NULL OR `ProcessedSize` > 0),

    CONSTRAINT `CK_Attachments_Status`
        CHECK (`Status` IN (0, 1, 2, 3, 4)),

    CONSTRAINT `CK_Attachments_ProcessingAttempts`
        CHECK (`ProcessingAttempts` >= 0),

    CONSTRAINT `CK_Attachments_NextAttemptAt`
        CHECK (
            (`Status` = 4 AND `NextAttemptAt` IS NOT NULL)
            OR
            (`Status` <> 4 AND `NextAttemptAt` IS NULL)
        ),

    CONSTRAINT `CK_Attachments_ProcessingStartedAt`
        CHECK (
            (`Status` = 1 AND `ProcessingStartedAt` IS NOT NULL)
            OR
            (`Status` <> 1 AND `ProcessingStartedAt` IS NULL)
        ),

    CONSTRAINT `CK_Attachments_ProcessedData`
        CHECK (
            (
                `Status` = 2
                AND `ProcessedAt` IS NOT NULL
                AND `ProcessedObjectKey` IS NOT NULL
                AND `ProcessedSize` IS NOT NULL
            )
            OR
            (
                `Status` <> 2
                AND `ProcessedAt` IS NULL
                AND `ProcessedObjectKey` IS NULL
                AND `ProcessedSize` IS NULL
            )
        ),

    CONSTRAINT `CK_Attachments_ErrorMessage`
        CHECK (
            (
                `Status` IN (3, 4)
                AND `ErrorMessage` IS NOT NULL
                AND CHAR_LENGTH(TRIM(`ErrorMessage`)) > 0
            )
            OR
            (
                `Status` NOT IN (3, 4)
                AND `ErrorMessage` IS NULL
            )
        ),

    UNIQUE INDEX `UX_Attachments_CommentId`
        (`CommentId`),

    INDEX `IX_Attachments_Status_CreatedAt_Id`
        (`Status`, `CreatedAt`, `Id`),

    INDEX `IX_Attachments_Processing_StartedAt_Id`
        (`Status`, `ProcessingStartedAt`, `Id`),

    INDEX `IX_Attachments_RetryableFailed_NextAttemptAt_Id`
        (`Status`, `NextAttemptAt`, `Id`)

) ENGINE = InnoDB;

-- ============================================================
-- OutboxMessages
-- ============================================================

CREATE TABLE `OutboxMessages` (
    `Id` CHAR(36) NOT NULL,
    `SequenceNumber` BIGINT NOT NULL AUTO_INCREMENT,
    `Type` VARCHAR(255) NOT NULL,
    `Payload` JSON NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    `ProcessedAt` DATETIME(6) NULL,
    `RetryCount` INT NOT NULL DEFAULT 0,
    `NextAttemptAt` DATETIME(6) NOT NULL,
    `ErrorMessage` VARCHAR(2000) NULL,
    `FailedAt` DATETIME(6) NULL,
    `RowVersion` BINARY(8) NOT NULL,

    CONSTRAINT `PK_OutboxMessages`
        PRIMARY KEY (`Id`),

    CONSTRAINT `CK_OutboxMessages_Id`
        CHECK (
            `Id` <> '00000000-0000-0000-0000-000000000000'
        ),

    CONSTRAINT `CK_OutboxMessages_Type_NotEmpty`
        CHECK (CHAR_LENGTH(TRIM(`Type`)) > 0),

    CONSTRAINT `CK_OutboxMessages_Payload`
        CHECK (JSON_TYPE(`Payload`) = 'OBJECT'),

    CONSTRAINT `CK_OutboxMessages_RetryCount`
        CHECK (`RetryCount` >= 0),

    CONSTRAINT `CK_OutboxMessages_State`
        CHECK (`ProcessedAt` IS NULL OR `FailedAt` IS NULL),

    CONSTRAINT `CK_OutboxMessages_NextAttemptAt`
        CHECK (`NextAttemptAt` >= `CreatedAt`),

    CONSTRAINT `CK_OutboxMessages_ProcessedAt`
        CHECK (
            `ProcessedAt` IS NULL
            OR `ProcessedAt` >= `CreatedAt`
        ),

    CONSTRAINT `CK_OutboxMessages_FailedAt`
        CHECK (
            `FailedAt` IS NULL
            OR `FailedAt` >= `CreatedAt`
        ),

    UNIQUE INDEX `UX_OutboxMessages_SequenceNumber`
        (`SequenceNumber`),

    INDEX `IX_OutboxMessages_Pending`
        (`ProcessedAt`, `FailedAt`, `NextAttemptAt`,
         `CreatedAt`, `SequenceNumber`),

    INDEX `IX_OutboxMessages_ProcessedAt`
        (`ProcessedAt`)

) ENGINE = InnoDB;

-- ============================================================
-- Attachment status mapping
-- ============================================================
-- 0 = Pending
-- 1 = Processing
-- 2 = Ready
-- 3 = Failed
-- 4 = RetryableFailed

-- ============================================================
-- Differences from the authoritative SQL Server schema
-- ============================================================
-- 1. DATETIME(6) has lower precision than DATETIME2(7).
-- 2. BINARY(8) does not implement SQL Server ROWVERSION behavior.
-- 3. Filtered indexes are represented by composite indexes.
-- 4. SQL Server INCLUDE columns are not reproduced.
-- 5. InnoDB clusters data by the primary key.
-- 6. UTC timestamp defaults are omitted.
-- 7. The self-reference CHECK involving the AUTO_INCREMENT
--    column is omitted due to MySQL CHECK restrictions.
-- 8. SQL Server migration history is intentionally omitted.
-- 9. CHAR(36) does not enforce native GUID semantics.
--
-- This script is a logical visualization model only.
-- Use schema.sql and EF Core migrations for the actual database.
