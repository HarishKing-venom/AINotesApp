using AzureNotesAPI.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AzureNotesAPI.Infrastructure.Data.Configurations;

public class NoteAttachmentConfiguration : IEntityTypeConfiguration<NoteAttachment>
{
    public void Configure(EntityTypeBuilder<NoteAttachment> builder)
    {
        builder.ToTable("NoteAttachments");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.BlobName)
            .IsRequired()
            .HasMaxLength(1024);

        builder.Property(a => a.OriginalFileName)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(a => a.ContentType)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(a => a.SizeBytes)
            .IsRequired();

        builder.Property(a => a.ExtractedText)
            .HasColumnType("nvarchar(max)");

        builder.Property(a => a.BlobSummary)
            .HasMaxLength(4000);

        builder.Property(a => a.UploadedAt)
            .IsRequired();

        builder.Property(a => a.UploadedBy)
            .IsRequired()
            .HasMaxLength(128);

        // Index for note-scoped attachment queries
        builder.HasIndex(a => a.NoteId)
            .HasDatabaseName("IX_NoteAttachments_NoteId");
    }
}
