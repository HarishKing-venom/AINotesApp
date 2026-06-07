using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Exceptions;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Application.Services;

public class NoteService : INoteService
{
    private readonly INoteRepository _noteRepository;
    private readonly IAIService _aiService;
    private readonly IAISummarizationQueue _summarizationQueue;
    private readonly ILogger<NoteService> _logger;

    public NoteService(
        INoteRepository noteRepository,
        IAIService aiService,
        IAISummarizationQueue summarizationQueue,
        ILogger<NoteService> logger)
    {
        _noteRepository = noteRepository;
        _aiService = aiService;
        _summarizationQueue = summarizationQueue;
        _logger = logger;
    }

    public async Task<NoteResponse> CreateAsync(CreateNoteRequest request, string ownerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ValidationException("OwnerId", "Owner ID must not be empty.");

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ValidationException("Title", "Title must not be empty.");

        if (string.IsNullOrWhiteSpace(request.Content))
            throw new ValidationException("Content", "Content must not be empty.");

        var existing = await _noteRepository.GetByOwnerAsync(ownerId, 1, int.MaxValue, cancellationToken);
        if (existing.Items.Any(n => string.Equals(n.Title, request.Title, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationException("Title", $"A note with the title '{request.Title}' already exists for this owner.");

        var note = new Note
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Content = request.Content,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsDeleted = false,
            AITags = new List<string>()
        };

        var created = await _noteRepository.AddAsync(note, cancellationToken);
        _logger.LogInformation("Note {NoteId} created by {OwnerId}", created.Id, ownerId);
        return MapToResponse(created);
    }

    public async Task<NoteResponse> UpdateAsync(Guid id, UpdateNoteRequest request, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ValidationException("Title", "Title must not be empty.");

        if (string.IsNullOrWhiteSpace(request.Content))
            throw new ValidationException("Content", "Content must not be empty.");

        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        // Guard: title uniqueness for this owner (excluding the current note)
        var ownerNotes = await _noteRepository.GetByOwnerAsync(note.OwnerId, 1, int.MaxValue, cancellationToken);
        var titleConflict = ownerNotes.Items.Any(n =>
            n.Id != id &&
            string.Equals(n.Title, request.Title, StringComparison.OrdinalIgnoreCase));

        if (titleConflict)
            throw new ValidationException("Title", $"A note with the title '{request.Title}' already exists for this owner.");

        note.Title = request.Title.Trim();
        note.Content = request.Content;
        note.UpdatedAt = DateTime.UtcNow;

        var updated = await _noteRepository.UpdateAsync(note, cancellationToken);
        _logger.LogInformation("Note {NoteId} updated by {CallerId}", id, callerId);
        return MapToResponse(updated);
    }

    public async Task SoftDeleteAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        await _noteRepository.SoftDeleteAsync(id, cancellationToken);
        _logger.LogInformation("Note {NoteId} soft-deleted by {CallerId}", id, callerId);
    }

    public async Task<NoteResponse> GetByIdAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);
        return MapToResponse(note);
    }

    public async Task<PagedResult<NoteResponse>> GetPagedAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var result = await _noteRepository.GetByOwnerAsync(ownerId, page, pageSize, cancellationToken);
        var mapped = result.Items.Select(MapToResponse).ToList();
        return new PagedResult<NoteResponse>(mapped, result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<NoteResponse> SummarizeAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        var summary = await _aiService.SummarizeAsync(note.Content, cancellationToken);
        var tags = await _aiService.GenerateTagsAsync(note.Content, cancellationToken);

        note.AISummary = summary;
        note.AITags = tags;
        note.UpdatedAt = DateTime.UtcNow;

        var updated = await _noteRepository.UpdateAsync(note, cancellationToken);
        _logger.LogInformation("Note {NoteId} summarized synchronously by {CallerId}", id, callerId);
        return MapToResponse(updated);
    }

    public async Task EnqueueSummarizationAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        await _summarizationQueue.EnqueueAsync(note.Id, note.Content, cancellationToken);
        _logger.LogInformation("Note {NoteId} enqueued for async summarization by {CallerId}", id, callerId);
    }

    public async Task<AskQuestionResponse> AskQuestionAsync(Guid id, string question, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ValidationException("Question", "Question must not be empty.");

        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        var answer = await _aiService.AnswerQuestionAsync(note.Content, question, cancellationToken);

        return new AskQuestionResponse
        {
            NoteId = id,
            Question = question,
            Answer = answer
        };
    }

    public async Task<NoteTagsResponse> GetTagsAsync(Guid id, string callerId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), id);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        return new NoteTagsResponse
        {
            NoteId = id,
            Tags = note.AITags ?? new List<string>()
        };
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static void EnforceOwnership(string ownerId, string callerId, bool isAdmin)
    {
        if (!isAdmin && !string.Equals(ownerId, callerId, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("You do not have access to this note.");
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
