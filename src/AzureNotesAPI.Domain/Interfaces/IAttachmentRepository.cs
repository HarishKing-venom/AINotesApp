using AzureNotesAPI.Domain.Entities;

namespace AzureNotesAPI.Domain.Interfaces;

public interface IAttachmentRepository
{
    Task<NoteAttachment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NoteAttachment>> GetByNoteIdAsync(Guid noteId, CancellationToken cancellationToken = default);
    Task<NoteAttachment> AddAsync(NoteAttachment attachment, CancellationToken cancellationToken = default);
    Task<NoteAttachment> UpdateAsync(NoteAttachment attachment, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
