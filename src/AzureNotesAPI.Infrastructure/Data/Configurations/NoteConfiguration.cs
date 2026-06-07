using AzureNotesAPI.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AzureNotesAPI.Infrastructure.Data.Configurations;

public class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.ToTable("Notes");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(n => n.Content)
            .IsRequired()
            .HasMaxLength(50000);

        builder.Property(n => n.AISummary)
            .HasMaxLength(2000);

        builder.Property(n => n.OwnerId)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(n => n.CreatedAt)
            .IsRequired();

        builder.Property(n => n.UpdatedAt)
            .IsRequired();

        builder.Property(n => n.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(n => n.DeletedAt);

        // Store AITags as a JSON column using EF Core 8 primitive collection support
        builder.PrimitiveCollection(n => n.AITags)
            .HasColumnType("nvarchar(max)")
            .HasColumnName("AITags");


        builder.HasMany(n => n.Attachments)
            .WithOne(a => a.Note)
            .HasForeignKey(a => a.NoteId)
            .OnDelete(DeleteBehavior.Cascade);

        // Index for owner-scoped queries
        builder.HasIndex(n => n.OwnerId)
            .HasDatabaseName("IX_Notes_OwnerId");

        // Index to support soft-delete purge queries
        builder.HasIndex(n => new { n.IsDeleted, n.DeletedAt })
            .HasDatabaseName("IX_Notes_IsDeleted_DeletedAt");

        // Global query filter: exclude soft-deleted notes from all queries
        builder.HasQueryFilter(n => !n.IsDeleted);
    }
}
