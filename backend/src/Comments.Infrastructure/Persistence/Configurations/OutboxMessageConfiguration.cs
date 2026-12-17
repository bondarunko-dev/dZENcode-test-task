using Comments.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comments.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration
    : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureIndexes(builder);
    }

    private static void ConfigureTable(
        EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_OutboxMessages_Id",
                "[Id] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_OutboxMessages_Type_NotEmpty",
                "LEN(TRIM([Type])) > 0");

            table.HasCheckConstraint(
                "CK_OutboxMessages_Payload",
                "ISJSON([Payload], OBJECT) = 1");

            table.HasCheckConstraint(
                "CK_OutboxMessages_RetryCount",
                "[RetryCount] >= 0");

            table.HasCheckConstraint(
                "CK_OutboxMessages_State",
                "[ProcessedAt] IS NULL OR [FailedAt] IS NULL");

            table.HasCheckConstraint(
                "CK_OutboxMessages_NextAttemptAt",
                "[NextAttemptAt] >= [CreatedAt]");

            table.HasCheckConstraint(
                "CK_OutboxMessages_ProcessedAt",
                "[ProcessedAt] IS NULL OR " +
                "[ProcessedAt] >= [CreatedAt]");

            table.HasCheckConstraint(
                "CK_OutboxMessages_FailedAt",
                "[FailedAt] IS NULL OR " +
                "[FailedAt] >= [CreatedAt]");
        });

        builder.HasKey(message => message.Id)
            .HasName("PK_OutboxMessages")
            .IsClustered(false);
    }

    private static void ConfigureProperties(
        EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.Property(message => message.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedNever();

        builder.Property(message => message.SequenceNumber)
            .HasColumnType("bigint")
            .UseIdentityColumn(1, 1);

        builder.Property(message => message.Type)
            .HasMaxLength(OutboxMessage.MaxTypeLength)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(message => message.Payload)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(message => message.CreatedAt)
            .IsRequired();

        builder.Property(message => message.ProcessedAt)
            .IsRequired(false);

        builder.Property(message => message.RetryCount)
            .HasColumnType("int")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(message => message.NextAttemptAt)
            .IsRequired();

        builder.Property(message => message.ErrorMessage)
            .HasMaxLength(OutboxMessage.MaxErrorMessageLength)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(message => message.FailedAt)
            .IsRequired(false);

        builder.Property(message => message.RowVersion)
            .IsRowVersion()
            .IsRequired();
    }

    private static void ConfigureIndexes(
        EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasIndex(message => message.SequenceNumber)
            .HasDatabaseName(
                "UX_OutboxMessages_SequenceNumber")
            .IsUnique()
            .IsClustered();

        builder.HasIndex(message => new
            {
                message.NextAttemptAt,
                message.CreatedAt,
                message.SequenceNumber
            })
            .HasDatabaseName(
                "IX_OutboxMessages_Pending")
            .HasFilter(
                "[ProcessedAt] IS NULL AND [FailedAt] IS NULL")
            .IncludeProperties(message => new
            {
                message.ProcessedAt,
                message.FailedAt
            });

        builder.HasIndex(message => message.ProcessedAt)
            .HasDatabaseName(
                "IX_OutboxMessages_ProcessedAt")
            .HasFilter("[ProcessedAt] IS NOT NULL");
    }
}
