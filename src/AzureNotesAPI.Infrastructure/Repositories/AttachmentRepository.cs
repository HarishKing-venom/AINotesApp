using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AzureNotesAPI.Infrastructure.Repositories;

public class AttachmentRepository : IAttachmentRepository
{
    private readonly NotesDbContext _db;

    public AttachmentRepository(NotesDbContext db)
    {
        _db = db;
    }

    public async Task<NoteAttachment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _db.NoteAttachments
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<NoteAttachment>> GetByNoteIdAsync(Guid noteId, CancellationToken cancellationToken = default)
    {
        return await _db.NoteAttachments
            .Where(a => a.NoteId == noteId)
            .OrderByDescending(a => a.UploadedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<NoteAttachment> AddAsync(NoteAttachment attachment, CancellationToken cancellationToken = default)
    {
        _db.NoteAttachments.Add(attachment);
        await _db.SaveChangesAsync(cancellationToken);
        return attachment;
    }

    public async Task<NoteAttachment> UpdateAsync(NoteAttachment attachment, CancellationToken cancellationToken = default)
    {
        _db.NoteAttachments.Update(attachment);
        await _db.SaveChangesAsync(cancellationToken);
        return attachment;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await _db.NoteAttachments.FindAsync(new object[] { id }, cancellationToken);
        if (attachment is null) return;

        _db.NoteAttachments.Remove(attachment);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
