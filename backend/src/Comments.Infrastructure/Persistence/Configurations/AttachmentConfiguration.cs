using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comments.Infrastructure.Persistence.Configurations;

public sealed class AttachmentConfiguration
    : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureRelationships(builder);
        ConfigureIndexes(builder);
    }

    private static void ConfigureTable(
        EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("Attachments", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_Attachments_FileName_NotEmpty",
                "LEN(TRIM([FileName])) > 0");

            table.HasCheckConstraint(
                "CK_Attachments_ContentType_NotEmpty",
                "LEN(TRIM([ContentType])) > 0");

            table.HasCheckConstraint(
                "CK_Attachments_OriginalObjectKey_NotEmpty",
                "LEN(TRIM([OriginalObjectKey])) > 0");

            table.HasCheckConstraint(
                "CK_Attachments_OriginalSize",
                "[OriginalSize] > 0");

            table.HasCheckConstraint(
                "CK_Attachments_ProcessedSize",
                "[ProcessedSize] IS NULL OR [ProcessedSize] > 0");

            table.HasCheckConstraint(
                "CK_Attachments_Status",
                "[Status] IN (0, 1, 2, 3, 4)");

            table.HasCheckConstraint(
                "CK_Attachments_ProcessingAttempts",
                "[ProcessingAttempts] >= 0");

            table.HasCheckConstraint(
                "CK_Attachments_NextAttemptAt",
                "([Status] = 4 AND [NextAttemptAt] IS NOT NULL) OR " +
                "([Status] <> 4 AND [NextAttemptAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_Attachments_ProcessingStartedAt",
                "([Status] = 1 AND [ProcessingStartedAt] IS NOT NULL) OR " +
                "([Status] <> 1 AND [ProcessingStartedAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_Attachments_ProcessedData",
                "([Status] = 2 AND " +
                "[ProcessedAt] IS NOT NULL AND " +
                "[ProcessedObjectKey] IS NOT NULL AND " +
                "[ProcessedSize] IS NOT NULL) OR " +
                "([Status] <> 2 AND " +
                "[ProcessedAt] IS NULL AND " +
                "[ProcessedObjectKey] IS NULL AND " +
                "[ProcessedSize] IS NULL)");

            table.HasCheckConstraint(
                "CK_Attachments_ErrorMessage",
                "([Status] IN (3, 4) AND " +
                "[ErrorMessage] IS NOT NULL AND " +
                "LEN(TRIM([ErrorMessage])) > 0) OR " +
                "([Status] NOT IN (3, 4) AND " +
                "[ErrorMessage] IS NULL)");
        });

        builder.HasKey(attachment => attachment.Id)
            .HasName("PK_Attachments")
            .IsClustered();
    }

    private static void ConfigureProperties(
        EntityTypeBuilder<Attachment> builder)
    {
        builder.Property(attachment => attachment.Id)
            .HasColumnType("bigint")
            .UseIdentityColumn(1, 1);

        builder.Property(attachment => attachment.CommentId)
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(attachment => attachment.FileName)
            .HasMaxLength(Attachment.MaxFileNameLength)
            .IsUnicode()
            .IsRequired();

        builder.Property(attachment => attachment.ContentType)
            .HasMaxLength(Attachment.MaxContentTypeLength)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(attachment => attachment.OriginalObjectKey)
            .HasMaxLength(Attachment.MaxObjectKeyLength)
            .IsUnicode()
            .IsRequired();

        builder.Property(attachment => attachment.ProcessedObjectKey)
            .HasMaxLength(Attachment.MaxObjectKeyLength)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(attachment => attachment.OriginalSize)
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(attachment => attachment.ProcessedSize)
            .HasColumnType("bigint")
            .IsRequired(false);

        builder.Property(attachment => attachment.Status)
            .HasConversion<byte>()
            .HasColumnType("tinyint")
            .IsRequired();

        builder.Property(attachment => attachment.ProcessingAttempts)
            .HasColumnType("int")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(attachment => attachment.NextAttemptAt)
            .IsRequired(false);

        builder.Property(attachment => attachment.ProcessingStartedAt)
            .IsRequired(false);

        builder.Property(attachment => attachment.ProcessedAt)
            .IsRequired(false);

        builder.Property(attachment => attachment.ErrorMessage)
            .HasMaxLength(Attachment.MaxErrorMessageLength)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(attachment => attachment.CreatedAt)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(attachment => attachment.RowVersion)
            .IsRowVersion()
            .IsRequired();

        builder.Ignore(attachment => attachment.DomainEvents);
    }

    private static void ConfigureRelationships(
        EntityTypeBuilder<Attachment> builder)
    {
        builder.HasOne(attachment => attachment.Comment)
            .WithOne(comment => comment.Attachment)
            .HasForeignKey<Attachment>(
                attachment => attachment.CommentId)
            .HasConstraintName(
                "FK_Attachments_Comments_CommentId")
            .OnDelete(DeleteBehavior.NoAction);
    }

    private static void ConfigureIndexes(
        EntityTypeBuilder<Attachment> builder)
    {
        builder.HasIndex(attachment => attachment.CommentId)
            .HasDatabaseName("UX_Attachments_CommentId")
            .IsUnique();

        builder.HasIndex(attachment => new
            {
                attachment.Status,
                attachment.CreatedAt,
                attachment.Id
            })
            .HasDatabaseName(
                "IX_Attachments_Status_CreatedAt_Id");

        builder.HasIndex(attachment => new
            {
                attachment.NextAttemptAt,
                attachment.Id
            })
            .HasDatabaseName(
                "IX_Attachments_RetryableFailed_NextAttemptAt_Id")
            .HasFilter("[Status] = 4")
            .IncludeProperties(attachment => attachment.Status);

        builder.HasIndex(attachment => new
            {
                attachment.ProcessingStartedAt,
                attachment.Id
            })
            .HasDatabaseName(
                "IX_Attachments_Processing_StartedAt_Id")
            .HasFilter("[Status] = 1")
            .IncludeProperties(attachment => attachment.Status);
    }
}
