using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Application.Services;
using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Exceptions;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AzureNotesAPI.Tests;

public class NoteServiceTests
{
    private readonly Mock<INoteRepository> _noteRepo = new();
    private readonly Mock<IAIService> _aiService = new();
    private readonly Mock<IAISummarizationQueue> _queue = new();
    private readonly NoteService _sut;

    private const string OwnerId = "user-aad-oid-001";
    private const string OtherUserId = "user-aad-oid-002";

    public NoteServiceTests()
    {
        _sut = new NoteService(
            _noteRepo.Object,
            _aiService.Object,
            _queue.Object,
            NullLogger<NoteService>.Instance);
    }

    // ─── CreateAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateAsync_ValidRequest_ReturnsNoteResponse()
    {
        // Arrange
        var request = new CreateNoteRequest { Title = "My Note", Content = "Some content" };
        _noteRepo.Setup(r => r.GetByOwnerAsync(OwnerId, 1, int.MaxValue, default))
            .ReturnsAsync(new PagedResult<Note>(new List<Note>(), 0, 1, int.MaxValue));
        _noteRepo.Setup(r => r.AddAsync(It.IsAny<Note>(), default))
            .ReturnsAsync((Note n, CancellationToken _) => n);

        // Act
        var result = await _sut.CreateAsync(request, OwnerId);

        // Assert
        Assert.Equal("My Note", result.Title);
        Assert.Equal("Some content", result.Content);
        Assert.Equal(OwnerId, result.OwnerId);
        Assert.NotEqual(Guid.Empty, result.Id);
    }

    [Fact]
    public async Task CreateAsync_EmptyOwnerId_ThrowsValidationException()
    {
        var request = new CreateNoteRequest { Title = "T", Content = "C" };
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(request, ""));
    }

    [Fact]
    public async Task CreateAsync_DuplicateTitle_ThrowsValidationException()
    {
        var existing = new Note { Id = Guid.NewGuid(), Title = "Duplicate", OwnerId = OwnerId };
        _noteRepo.Setup(r => r.GetByOwnerAsync(OwnerId, 1, int.MaxValue, default))
            .ReturnsAsync(new PagedResult<Note>(new List<Note> { existing }, 1, 1, int.MaxValue));

        var request = new CreateNoteRequest { Title = "duplicate", Content = "Content" };
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(request, OwnerId));
    }

    // ─── GetByIdAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetByIdAsync_OwnerAccess_ReturnsNote()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var result = await _sut.GetByIdAsync(noteId, OwnerId, isAdmin: false);

        Assert.Equal(noteId, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_AdminAccess_ReturnsNoteOwnedByOther()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        // Admin can access any note
        var result = await _sut.GetByIdAsync(noteId, OwnerId, isAdmin: true);

        Assert.Equal(noteId, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_NonOwnerNonAdmin_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.GetByIdAsync(noteId, OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task GetByIdAsync_NoteNotFound_ThrowsNotFoundException()
    {
        _noteRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), default))
            .ReturnsAsync((Note?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.GetByIdAsync(Guid.NewGuid(), OwnerId, isAdmin: false));
    }

    // ─── UpdateAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAsync_OwnerUpdatesOwnNote_ReturnsUpdatedNote()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _noteRepo.Setup(r => r.GetByOwnerAsync(OwnerId, 1, int.MaxValue, default))
            .ReturnsAsync(new PagedResult<Note>(new List<Note> { note }, 1, 1, int.MaxValue));
        _noteRepo.Setup(r => r.UpdateAsync(It.IsAny<Note>(), default))
            .ReturnsAsync((Note n, CancellationToken _) => n);

        var request = new UpdateNoteRequest { Title = "Updated Title", Content = "Updated content" };
        var result = await _sut.UpdateAsync(noteId, request, OwnerId, isAdmin: false);

        Assert.Equal("Updated Title", result.Title);
    }

    [Fact]
    public async Task UpdateAsync_NonOwner_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var request = new UpdateNoteRequest { Title = "X", Content = "Y" };
        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateAsync(noteId, request, OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UpdateAsync_TitleConflictWithAnotherNote_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId, title: "Original");
        var other = BuildNote(Guid.NewGuid(), OwnerId, title: "Taken");

        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _noteRepo.Setup(r => r.GetByOwnerAsync(OwnerId, 1, int.MaxValue, default))
            .ReturnsAsync(new PagedResult<Note>(new List<Note> { note, other }, 2, 1, int.MaxValue));

        var request = new UpdateNoteRequest { Title = "taken", Content = "Content" };
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.UpdateAsync(noteId, request, OwnerId, isAdmin: false));
    }

    // ─── SoftDeleteAsync ──────────────────────────────────────────────────────

    [Fact]
    public async Task SoftDeleteAsync_Owner_CallsRepository()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _noteRepo.Setup(r => r.SoftDeleteAsync(noteId, default)).Returns(Task.CompletedTask);

        await _sut.SoftDeleteAsync(noteId, OwnerId, isAdmin: false);

        _noteRepo.Verify(r => r.SoftDeleteAsync(noteId, default), Times.Once);
    }

    [Fact]
    public async Task SoftDeleteAsync_NonOwner_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.SoftDeleteAsync(noteId, OwnerId, isAdmin: false));
    }

    // ─── SummarizeAsync ───────────────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_ValidNote_UpdatesSummaryAndTags()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _aiService.Setup(a => a.SummarizeAsync(note.Content, default)).ReturnsAsync("A summary.");
        _aiService.Setup(a => a.GenerateTagsAsync(note.Content, default))
            .ReturnsAsync(new List<string> { "tag1", "tag2" });
        _noteRepo.Setup(r => r.UpdateAsync(It.IsAny<Note>(), default))
            .ReturnsAsync((Note n, CancellationToken _) => n);

        var result = await _sut.SummarizeAsync(noteId, OwnerId, isAdmin: false);

        Assert.Equal("A summary.", result.AISummary);
        Assert.Contains("tag1", result.AITags);
    }

    // ─── EnqueueSummarizationAsync ────────────────────────────────────────────

    [Fact]
    public async Task EnqueueSummarizationAsync_ValidNote_CallsQueue()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _queue.Setup(q => q.EnqueueAsync(noteId, note.Content, default)).Returns(Task.CompletedTask);

        await _sut.EnqueueSummarizationAsync(noteId, OwnerId, isAdmin: false);

        _queue.Verify(q => q.EnqueueAsync(noteId, note.Content, default), Times.Once);
    }

    // ─── AskQuestionAsync ─────────────────────────────────────────────────────

    [Fact]
    public async Task AskQuestionAsync_ValidQuestion_ReturnsAnswer()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _aiService.Setup(a => a.AnswerQuestionAsync(note.Content, "What is this?", default))
            .ReturnsAsync("It is a test note.");

        var result = await _sut.AskQuestionAsync(noteId, "What is this?", OwnerId, isAdmin: false);

        Assert.Equal("It is a test note.", result.Answer);
        Assert.Equal("What is this?", result.Question);
    }

    [Fact]
    public async Task AskQuestionAsync_EmptyQuestion_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.AskQuestionAsync(noteId, "  ", OwnerId, isAdmin: false));
    }

    // ─── GetTagsAsync ─────────────────────────────────────────────────────────

    [Fact]
    public async Task GetTagsAsync_NoteWithTags_ReturnsTags()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        note.AITags = new List<string> { "azure", "dotnet" };
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var result = await _sut.GetTagsAsync(noteId, OwnerId, isAdmin: false);

        Assert.Equal(2, result.Tags.Count);
        Assert.Contains("azure", result.Tags);
    }

    // ─── GetPagedAsync ────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPagedAsync_ReturnsPagedResult()
    {
        var notes = Enumerable.Range(1, 5)
            .Select(i => BuildNote(Guid.NewGuid(), OwnerId, title: $"Note {i}"))
            .ToList();

        _noteRepo.Setup(r => r.GetByOwnerAsync(OwnerId, 1, 20, default))
            .ReturnsAsync(new PagedResult<Note>(notes, 5, 1, 20));

        var result = await _sut.GetPagedAsync(OwnerId, 1, 20);

        Assert.Equal(5, result.TotalCount);
        Assert.Equal(5, result.Items.Count);
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────

    private static Note BuildNote(Guid id, string ownerId, string title = "Test Note") => new()
    {
        Id = id,
        Title = title,
        Content = "Test content for the note.",
        OwnerId = ownerId,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
        AITags = new List<string>()
    };
}
