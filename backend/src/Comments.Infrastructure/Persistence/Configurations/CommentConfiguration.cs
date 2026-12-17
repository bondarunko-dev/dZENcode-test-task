using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Comments.Infrastructure.Persistence.Configurations;

public sealed class CommentConfiguration
    : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureRelationships(builder);
        ConfigureIndexes(builder);
    }

    private static void ConfigureTable(
        EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("Comments", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_Comments_ParentCommentId",
                "[ParentCommentId] IS NULL OR [ParentCommentId] <> [Id]");

            table.HasCheckConstraint(
                "CK_Comments_UserName_NotEmpty",
                "LEN(TRIM([UserName])) > 0");

            table.HasCheckConstraint(
                "CK_Comments_Email_NotEmpty",
                "LEN(TRIM([Email])) > 0");

            table.HasCheckConstraint(
                "CK_Comments_Text_NotEmpty",
                "LEN(TRIM([Text])) > 0");
        });

        builder.HasKey(comment => comment.Id)
            .HasName("PK_Comments")
            .IsClustered();
    }

    private static void ConfigureProperties(
        EntityTypeBuilder<Comment> builder)
    {
        builder.Property(comment => comment.Id)
            .HasColumnType("bigint")
            .UseIdentityColumn(1, 1);

        builder.Property(comment => comment.ParentCommentId)
            .HasColumnType("bigint")
            .IsRequired(false);

        builder.Property(comment => comment.UserName)
            .HasMaxLength(Comment.MaxUserNameLength)
            .IsUnicode()
            .IsRequired();

        builder.Property(comment => comment.Email)
            .HasMaxLength(Comment.MaxEmailLength)
            .IsUnicode()
            .IsRequired();

        builder.Property(comment => comment.HomePage)
            .HasMaxLength(Comment.MaxHomePageLength)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(comment => comment.Text)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(comment => comment.CreatedAt)
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Ignore(comment => comment.DomainEvents);
    }

    private static void ConfigureRelationships(
        EntityTypeBuilder<Comment> builder)
    {
        builder.HasOne(comment => comment.ParentComment)
            .WithMany(comment => comment.Replies)
            .HasForeignKey(comment => comment.ParentCommentId)
            .HasConstraintName("FK_Comments_Comments_ParentCommentId")
            .OnDelete(DeleteBehavior.NoAction);

        builder.Navigation(comment => comment.Replies)
            .HasField("_replies")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureIndexes(
        EntityTypeBuilder<Comment> builder)
    {
        builder.HasIndex(comment => new
            {
                comment.ParentCommentId,
                comment.CreatedAt,
                comment.Id
            })
            .HasDatabaseName(
                "IX_Comments_ParentCommentId_CreatedAt_Id");

        builder.HasIndex(comment => new
            {
                comment.UserName,
                comment.Id
            })
            .HasDatabaseName("IX_Comments_Root_UserName_Id")
            .HasFilter("[ParentCommentId] IS NULL")
            .IncludeProperties(comment => comment.ParentCommentId);

        builder.HasIndex(comment => new
            {
                comment.Email,
                comment.Id
            })
            .HasDatabaseName("IX_Comments_Root_Email_Id")
            .HasFilter("[ParentCommentId] IS NULL")
            .IncludeProperties(comment => comment.ParentCommentId);
    }
}
