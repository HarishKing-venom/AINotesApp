using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Application.Services;
using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Exceptions;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AzureNotesAPI.Tests;

public class AttachmentServiceTests
{
    private readonly Mock<INoteRepository> _noteRepo = new();
    private readonly Mock<IAttachmentRepository> _attachmentRepo = new();
    private readonly Mock<IBlobStorageService> _blobStorage = new();
    private readonly AttachmentService _sut;

    private const string OwnerId = "user-aad-oid-001";
    private const string OtherUserId = "user-aad-oid-002";

    public AttachmentServiceTests()
    {
        _sut = new AttachmentService(
            _noteRepo.Object,
            _attachmentRepo.Object,
            _blobStorage.Object,
            NullLogger<AttachmentService>.Instance);
    }

    // ─── UploadAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task UploadAsync_ValidPdf_UploadsAndReturnsAttachment()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var pdfBytes = BuildPdfStream();
        _blobStorage.Setup(b => b.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "application/pdf", default))
            .ReturnsAsync(new BlobUploadResult("owner/note/guid_test.pdf", "https://blob/test.pdf", pdfBytes.Length));
        _attachmentRepo.Setup(r => r.AddAsync(It.IsAny<NoteAttachment>(), default))
            .ReturnsAsync((NoteAttachment a, CancellationToken _) => a);

        var result = await _sut.UploadAsync(noteId, pdfBytes, "test.pdf", "application/pdf", OwnerId, isAdmin: false);

        Assert.Equal("test.pdf", result.OriginalFileName);
        Assert.Equal("application/pdf", result.ContentType);
        Assert.Equal(noteId, result.NoteId);
        _blobStorage.Verify(b => b.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "application/pdf", default), Times.Once);
    }

    [Fact]
    public async Task UploadAsync_ValidPng_UploadsSuccessfully()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var pngStream = BuildPngStream();
        _blobStorage.Setup(b => b.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "image/png", default))
            .ReturnsAsync(new BlobUploadResult("owner/note/guid_test.png", "https://blob/test.png", pngStream.Length));
        _attachmentRepo.Setup(r => r.AddAsync(It.IsAny<NoteAttachment>(), default))
            .ReturnsAsync((NoteAttachment a, CancellationToken _) => a);

        var result = await _sut.UploadAsync(noteId, pngStream, "test.png", "image/png", OwnerId, isAdmin: false);

        Assert.Equal("image/png", result.ContentType);
    }

    [Fact]
    public async Task UploadAsync_DisallowedContentType_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var stream = new MemoryStream(new byte[100]);
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.UploadAsync(noteId, stream, "malware.exe", "application/x-msdownload", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_PdfWithWrongMagicBytes_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        // Claim PDF but send PNG magic bytes
        var fakeStream = BuildPngStream();
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.UploadAsync(noteId, fakeStream, "fake.pdf", "application/pdf", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_PngWithWrongMagicBytes_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        // Claim PNG but send PDF magic bytes
        var fakeStream = BuildPdfStream();
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.UploadAsync(noteId, fakeStream, "fake.png", "image/png", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_FileTooLarge_ThrowsValidationException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        // 11 MB — exceeds 10 MB limit
        var oversized = new MemoryStream(new byte[11 * 1024 * 1024]);
        await Assert.ThrowsAsync<ValidationException>(
            () => _sut.UploadAsync(noteId, oversized, "big.pdf", "application/pdf", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_NoteNotFound_ThrowsNotFoundException()
    {
        _noteRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), default)).ReturnsAsync((Note?)null);

        var stream = BuildPdfStream();
        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.UploadAsync(Guid.NewGuid(), stream, "test.pdf", "application/pdf", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_NonOwnerNonAdmin_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var stream = BuildPdfStream();
        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UploadAsync(noteId, stream, "test.pdf", "application/pdf", OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task UploadAsync_AdminCanUploadToOtherUsersNote()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var pdfStream = BuildPdfStream();
        _blobStorage.Setup(b => b.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "application/pdf", default))
            .ReturnsAsync(new BlobUploadResult("other/note/guid_test.pdf", "https://blob/test.pdf", pdfStream.Length));
        _attachmentRepo.Setup(r => r.AddAsync(It.IsAny<NoteAttachment>(), default))
            .ReturnsAsync((NoteAttachment a, CancellationToken _) => a);

        var result = await _sut.UploadAsync(noteId, pdfStream, "test.pdf", "application/pdf", OwnerId, isAdmin: true);

        Assert.Equal(noteId, result.NoteId);
    }

    // ─── ListAsync ────────────────────────────────────────────────────────────

    [Fact]
    public async Task ListAsync_Owner_ReturnsAttachments()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        var attachments = new List<NoteAttachment>
        {
            BuildAttachment(noteId, "file1.pdf"),
            BuildAttachment(noteId, "file2.txt")
        };
        _attachmentRepo.Setup(r => r.GetByNoteIdAsync(noteId, default))
            .ReturnsAsync(attachments);

        var result = await _sut.ListAsync(noteId, OwnerId, isAdmin: false);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task ListAsync_NonOwner_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.ListAsync(noteId, OwnerId, isAdmin: false));
    }

    // ─── GetDownloadUrlAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task GetDownloadUrlAsync_ValidRequest_ReturnsSasUrl()
    {
        var noteId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        var attachment = BuildAttachment(noteId, "file.pdf", attachmentId);

        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _attachmentRepo.Setup(r => r.GetByIdAsync(attachmentId, default)).ReturnsAsync(attachment);
        _blobStorage.Setup(b => b.GenerateSasUrlAsync(attachment.BlobName, TimeSpan.FromMinutes(15), default))
            .ReturnsAsync("https://blob/file.pdf?sas=token");

        var result = await _sut.GetDownloadUrlAsync(noteId, attachmentId, OwnerId, isAdmin: false);

        Assert.Equal("https://blob/file.pdf?sas=token", result.SasUrl);
        Assert.Equal(attachmentId, result.AttachmentId);
    }

    [Fact]
    public async Task GetDownloadUrlAsync_AttachmentBelongsToDifferentNote_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var otherNoteId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        // Attachment belongs to a different note
        var attachment = BuildAttachment(otherNoteId, "file.pdf", attachmentId);

        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _attachmentRepo.Setup(r => r.GetByIdAsync(attachmentId, default)).ReturnsAsync(attachment);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.GetDownloadUrlAsync(noteId, attachmentId, OwnerId, isAdmin: false));
    }

    // ─── DeleteAsync ──────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteAsync_Owner_DeletesBlobAndRecord()
    {
        var noteId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        var attachment = BuildAttachment(noteId, "file.pdf", attachmentId);

        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _attachmentRepo.Setup(r => r.GetByIdAsync(attachmentId, default)).ReturnsAsync(attachment);
        _blobStorage.Setup(b => b.DeleteAsync(attachment.BlobName, default)).Returns(Task.CompletedTask);
        _attachmentRepo.Setup(r => r.DeleteAsync(attachmentId, default)).Returns(Task.CompletedTask);

        await _sut.DeleteAsync(noteId, attachmentId, OwnerId, isAdmin: false);

        _blobStorage.Verify(b => b.DeleteAsync(attachment.BlobName, default), Times.Once);
        _attachmentRepo.Verify(r => r.DeleteAsync(attachmentId, default), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_NonOwner_ThrowsForbiddenException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OtherUserId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.DeleteAsync(noteId, Guid.NewGuid(), OwnerId, isAdmin: false));
    }

    [Fact]
    public async Task DeleteAsync_AttachmentNotFound_ThrowsNotFoundException()
    {
        var noteId = Guid.NewGuid();
        var note = BuildNote(noteId, OwnerId);
        _noteRepo.Setup(r => r.GetByIdAsync(noteId, default)).ReturnsAsync(note);
        _attachmentRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), default))
            .ReturnsAsync((NoteAttachment?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _sut.DeleteAsync(noteId, Guid.NewGuid(), OwnerId, isAdmin: false));
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────

    private static Note BuildNote(Guid id, string ownerId) => new()
    {
        Id = id,
        Title = "Test Note",
        Content = "Test content.",
        OwnerId = ownerId,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
        AITags = new List<string>()
    };

    private static NoteAttachment BuildAttachment(Guid noteId, string fileName, Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        NoteId = noteId,
        BlobName = $"owner/{noteId}/{Guid.NewGuid()}_{fileName}",
        OriginalFileName = fileName,
        ContentType = "application/pdf",
        SizeBytes = 1024,
        UploadedAt = DateTime.UtcNow,
        UploadedBy = OwnerId
    };

    /// <summary>Seekable MemoryStream with valid PDF magic bytes (%PDF).</summary>
    private static MemoryStream BuildPdfStream()
    {
        var bytes = new byte[1024];
        bytes[0] = 0x25; // %
        bytes[1] = 0x50; // P
        bytes[2] = 0x44; // D
        bytes[3] = 0x46; // F
        return new MemoryStream(bytes);
    }

    /// <summary>Seekable MemoryStream with valid PNG magic bytes.</summary>
    private static MemoryStream BuildPngStream()
    {
        var bytes = new byte[1024];
        bytes[0] = 0x89;
        bytes[1] = 0x50; // P
        bytes[2] = 0x4E; // N
        bytes[3] = 0x47; // G
        bytes[4] = 0x0D;
        bytes[5] = 0x0A;
        bytes[6] = 0x1A;
        bytes[7] = 0x0A;
        return new MemoryStream(bytes);
    }
}
