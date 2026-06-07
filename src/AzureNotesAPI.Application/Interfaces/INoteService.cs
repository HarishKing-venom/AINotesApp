using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Domain.ValueObjects;

namespace AzureNotesAPI.Application.Interfaces;

public interface INoteService
{
    Task<NoteResponse> CreateAsync(CreateNoteRequest request, string ownerId, CancellationToken cancellationToken = default);
    Task<NoteResponse> UpdateAsync(Guid id, UpdateNoteRequest request, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task SoftDeleteAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<NoteResponse> GetByIdAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<PagedResult<NoteResponse>> GetPagedAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<NoteResponse> SummarizeAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task EnqueueSummarizationAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<AskQuestionResponse> AskQuestionAsync(Guid id, string question, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<NoteTagsResponse> GetTagsAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
}
