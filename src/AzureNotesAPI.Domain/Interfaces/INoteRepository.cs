using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.ValueObjects;

namespace AzureNotesAPI.Domain.Interfaces;

public interface INoteRepository
{
    Task<Note?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<Note>> GetByOwnerAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<Note>> GetAllAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<Note> AddAsync(Note note, CancellationToken cancellationToken = default);
    Task<Note> UpdateAsync(Note note, CancellationToken cancellationToken = default);
    Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<int> HardDeleteOlderThanAsync(DateTime threshold, CancellationToken cancellationToken = default);
}
