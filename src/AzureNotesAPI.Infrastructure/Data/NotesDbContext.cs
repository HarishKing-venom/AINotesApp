using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;

namespace AzureNotesAPI.Infrastructure.Data;

public class NotesDbContext : DbContext
{
    public NotesDbContext(DbContextOptions<NotesDbContext> options) : base(options) { }

    public DbSet<Note> Notes => Set<Note>();
    public DbSet<NoteAttachment> NoteAttachments => Set<NoteAttachment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new NoteConfiguration());
        modelBuilder.ApplyConfiguration(new NoteAttachmentConfiguration());
    }
}
