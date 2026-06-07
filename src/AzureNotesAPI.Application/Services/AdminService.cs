using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Application.Services;

public class AdminService : IAdminService
{
    private readonly INoteRepository _noteRepository;
    private readonly IAttachmentRepository _attachmentRepository;
    private readonly ILogger<AdminService> _logger;

    public AdminService(
        INoteRepository noteRepository,
        IAttachmentRepository attachmentRepository,
        ILogger<AdminService> logger)
    {
        _noteRepository = noteRepository;
        _attachmentRepository = attachmentRepository;
        _logger = logger;
    }

    public async Task<PagedResult<NoteResponse>> GetAllNotesAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var result = await _noteRepository.GetAllAsync(page, pageSize, cancellationToken);
        var mapped = result.Items.Select(MapToResponse).ToList();
        return new PagedResult<NoteResponse>(mapped, result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<AdminStatsResponse> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        // Fetch all notes (unpaged) to compute aggregates
        var allNotes = await _noteRepository.GetAllAsync(1, int.MaxValue, cancellationToken);

        int totalNotes = allNotes.TotalCount;
        int totalAttachments = 0;
        long totalStorageBytes = 0;

        foreach (var note in allNotes.Items)
        {
            var attachments = await _attachmentRepository.GetByNoteIdAsync(note.Id, cancellationToken);
            totalAttachments += attachments.Count;
            totalStorageBytes += attachments.Sum(a => a.SizeBytes);
        }

        // AI summarization call count is tracked as a custom metric in Application Insights.
        // We read the flushed metric value from the in-memory channel here as a best-effort
        // count; in production this would be queried from the App Insights REST API or a
        // dedicated counter table. For now we return 0 and let the telemetry dashboard show
        // the real value.
        int aiCallCount = 0;

        _logger.LogInformation("Admin stats computed: {Notes} notes, {Attachments} attachments, {Bytes} bytes",
            totalNotes, totalAttachments, totalStorageBytes);

        return new AdminStatsResponse
        {
            TotalNoteCount = totalNotes,
            TotalAttachmentCount = totalAttachments,
            TotalStorageBytes = totalStorageBytes,
            TotalAISummarizationCalls = aiCallCount
        };
    }

    private static NoteResponse MapToResponse(Note note) => new()
    {
        Id = note.Id,
        Title = note.Title,
        Content = note.Content,
        AISummary = note.AISummary,
        AITags = note.AITags ?? new List<string>(),
        OwnerId = note.OwnerId,
        CreatedAt = note.CreatedAt,
        UpdatedAt = note.UpdatedAt,
        AttachmentCount = note.Attachments?.Count ?? 0
    };
}
