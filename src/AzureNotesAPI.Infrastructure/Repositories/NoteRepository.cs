using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Domain.ValueObjects;
using AzureNotesAPI.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AzureNotesAPI.Infrastructure.Repositories;

public class NoteRepository : INoteRepository
{
    private readonly NotesDbContext _db;

    public NoteRepository(NotesDbContext db)
    {
        _db = db;
    }

    public async Task<Note?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _db.Notes
            .Include(n => n.Attachments)
            .FirstOrDefaultAsync(n => n.Id == id, cancellationToken);
    }

    public async Task<PagedResult<Note>> GetByOwnerAsync(
        string ownerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Notes
            .Include(n => n.Attachments)
            .Where(n => n.OwnerId == ownerId)
            .OrderByDescending(n => n.UpdatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Note>(items, totalCount, page, pageSize);
    }

    public async Task<PagedResult<Note>> GetAllAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Notes
            .Include(n => n.Attachments)
            .OrderByDescending(n => n.UpdatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Note>(items, totalCount, page, pageSize);
    }

    public async Task<Note> AddAsync(Note note, CancellationToken cancellationToken = default)
    {
        _db.Notes.Add(note);
        await _db.SaveChangesAsync(cancellationToken);
        return note;
    }

    public async Task<Note> UpdateAsync(Note note, CancellationToken cancellationToken = default)
    {
        _db.Notes.Update(note);
        await _db.SaveChangesAsync(cancellationToken);
        return note;
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var note = await _db.Notes.FindAsync(new object[] { id }, cancellationToken);
        if (note is null) return;

        note.IsDeleted = true;
        note.DeletedAt = DateTime.UtcNow;
        note.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> HardDeleteOlderThanAsync(DateTime threshold, CancellationToken cancellationToken = default)
    {
        // IgnoreQueryFilters so we can see soft-deleted records
        var notes = await _db.Notes
            .IgnoreQueryFilters()
            .Include(n => n.Attachments)
            .Where(n => n.IsDeleted && n.DeletedAt != null && n.DeletedAt < threshold)
            .ToListAsync(cancellationToken);

        if (notes.Count == 0) return 0;

        _db.Notes.RemoveRange(notes);
        await _db.SaveChangesAsync(cancellationToken);
        return notes.Count;
    }
}
