using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Comments.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216153525_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "dbo");

        migrationBuilder.CreateTable(
            name: "Comments",
            schema: "dbo",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ParentCommentId = table.Column<long>(type: "bigint", nullable: true),
                UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                HomePage = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Comments", x => x.Id)
                    .Annotation("SqlServer:Clustered", true);
                table.CheckConstraint("CK_Comments_Email_NotEmpty", "LEN(TRIM([Email])) > 0");
                table.CheckConstraint("CK_Comments_ParentCommentId", "[ParentCommentId] IS NULL OR [ParentCommentId] <> [Id]");
                table.CheckConstraint("CK_Comments_Text_NotEmpty", "LEN(TRIM([Text])) > 0");
                table.CheckConstraint("CK_Comments_UserName_NotEmpty", "LEN(TRIM([UserName])) > 0");
                table.ForeignKey(
                    name: "FK_Comments_Comments_ParentCommentId",
                    column: x => x.ParentCommentId,
                    principalSchema: "dbo",
                    principalTable: "Comments",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "dbo",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Type = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                ProcessedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                RetryCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                NextAttemptAt = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                FailedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id)
                    .Annotation("SqlServer:Clustered", false);
                table.CheckConstraint("CK_OutboxMessages_FailedAt", "[FailedAt] IS NULL OR [FailedAt] >= [CreatedAt]");
                table.CheckConstraint("CK_OutboxMessages_Id", "[Id] <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_OutboxMessages_NextAttemptAt", "[NextAttemptAt] >= [CreatedAt]");
                table.CheckConstraint("CK_OutboxMessages_Payload", "ISJSON([Payload], OBJECT) = 1");
                table.CheckConstraint("CK_OutboxMessages_ProcessedAt", "[ProcessedAt] IS NULL OR [ProcessedAt] >= [CreatedAt]");
                table.CheckConstraint("CK_OutboxMessages_RetryCount", "[RetryCount] >= 0");
                table.CheckConstraint("CK_OutboxMessages_State", "[ProcessedAt] IS NULL OR [FailedAt] IS NULL");
                table.CheckConstraint("CK_OutboxMessages_Type_NotEmpty", "LEN(TRIM([Type])) > 0");
            });

        migrationBuilder.CreateTable(
            name: "Attachments",
            schema: "dbo",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CommentId = table.Column<long>(type: "bigint", nullable: false),
                FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                ContentType = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                OriginalObjectKey = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                ProcessedObjectKey = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                OriginalSize = table.Column<long>(type: "bigint", nullable: false),
                ProcessedSize = table.Column<long>(type: "bigint", nullable: true),
                Status = table.Column<byte>(type: "tinyint", nullable: false),
                ProcessingAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                NextAttemptAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                ProcessingStartedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                ProcessedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Attachments", x => x.Id)
                    .Annotation("SqlServer:Clustered", true);
                table.CheckConstraint("CK_Attachments_ContentType_NotEmpty", "LEN(TRIM([ContentType])) > 0");
                table.CheckConstraint("CK_Attachments_ErrorMessage", "([Status] IN (3, 4) AND [ErrorMessage] IS NOT NULL AND LEN(TRIM([ErrorMessage])) > 0) OR ([Status] NOT IN (3, 4) AND [ErrorMessage] IS NULL)");
                table.CheckConstraint("CK_Attachments_FileName_NotEmpty", "LEN(TRIM([FileName])) > 0");
                table.CheckConstraint("CK_Attachments_NextAttemptAt", "([Status] = 4 AND [NextAttemptAt] IS NOT NULL) OR ([Status] <> 4 AND [NextAttemptAt] IS NULL)");
                table.CheckConstraint("CK_Attachments_OriginalObjectKey_NotEmpty", "LEN(TRIM([OriginalObjectKey])) > 0");
                table.CheckConstraint("CK_Attachments_OriginalSize", "[OriginalSize] > 0");
                table.CheckConstraint("CK_Attachments_ProcessedData", "([Status] = 2 AND [ProcessedAt] IS NOT NULL AND [ProcessedObjectKey] IS NOT NULL AND [ProcessedSize] IS NOT NULL) OR ([Status] <> 2 AND [ProcessedAt] IS NULL AND [ProcessedObjectKey] IS NULL AND [ProcessedSize] IS NULL)");
                table.CheckConstraint("CK_Attachments_ProcessedSize", "[ProcessedSize] IS NULL OR [ProcessedSize] > 0");
                table.CheckConstraint("CK_Attachments_ProcessingAttempts", "[ProcessingAttempts] >= 0");
                table.CheckConstraint("CK_Attachments_ProcessingStartedAt", "([Status] = 1 AND [ProcessingStartedAt] IS NOT NULL) OR ([Status] <> 1 AND [ProcessingStartedAt] IS NULL)");
                table.CheckConstraint("CK_Attachments_Status", "[Status] IN (0, 1, 2, 3, 4)");
                table.ForeignKey(
                    name: "FK_Attachments_Comments_CommentId",
                    column: x => x.CommentId,
                    principalSchema: "dbo",
                    principalTable: "Comments",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateIndex(
            name: "IX_Attachments_Processing_StartedAt_Id",
            schema: "dbo",
            table: "Attachments",
            columns: new[] { "ProcessingStartedAt", "Id" },
            filter: "[Status] = 1")
            .Annotation("SqlServer:Include", new[] { "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Attachments_RetryableFailed_NextAttemptAt_Id",
            schema: "dbo",
            table: "Attachments",
            columns: new[] { "NextAttemptAt", "Id" },
            filter: "[Status] = 4")
            .Annotation("SqlServer:Include", new[] { "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_Attachments_Status_CreatedAt_Id",
            schema: "dbo",
            table: "Attachments",
            columns: new[] { "Status", "CreatedAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "UX_Attachments_CommentId",
            schema: "dbo",
            table: "Attachments",
            column: "CommentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Comments_ParentCommentId_CreatedAt_Id",
            schema: "dbo",
            table: "Comments",
            columns: new[] { "ParentCommentId", "CreatedAt", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_Comments_Root_Email_Id",
            schema: "dbo",
            table: "Comments",
            columns: new[] { "Email", "Id" },
            filter: "[ParentCommentId] IS NULL")
            .Annotation("SqlServer:Include", new[] { "ParentCommentId" });

        migrationBuilder.CreateIndex(
            name: "IX_Comments_Root_UserName_Id",
            schema: "dbo",
            table: "Comments",
            columns: new[] { "UserName", "Id" },
            filter: "[ParentCommentId] IS NULL")
            .Annotation("SqlServer:Include", new[] { "ParentCommentId" });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Pending",
            schema: "dbo",
            table: "OutboxMessages",
            columns: new[] { "NextAttemptAt", "CreatedAt", "SequenceNumber" },
            filter: "[ProcessedAt] IS NULL AND [FailedAt] IS NULL")
            .Annotation("SqlServer:Include", new[] { "ProcessedAt", "FailedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAt",
            schema: "dbo",
            table: "OutboxMessages",
            column: "ProcessedAt",
            filter: "[ProcessedAt] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UX_OutboxMessages_SequenceNumber",
            schema: "dbo",
            table: "OutboxMessages",
            column: "SequenceNumber",
            unique: true)
            .Annotation("SqlServer:Clustered", true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Attachments",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "dbo");

        migrationBuilder.DropTable(
            name: "Comments",
            schema: "dbo");
    }
}
