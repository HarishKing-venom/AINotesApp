using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Entities;
using AzureNotesAPI.Domain.Exceptions;
using AzureNotesAPI.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Application.Services;

public class AttachmentService : IAttachmentService
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "text/plain",
        "text/markdown",
        "image/png",
        "image/jpeg",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    };

    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private readonly INoteRepository _noteRepository;
    private readonly IAttachmentRepository _attachmentRepository;
    private readonly IBlobStorageService _blobStorageService;
    private readonly ILogger<AttachmentService> _logger;

    public AttachmentService(
        INoteRepository noteRepository,
        IAttachmentRepository attachmentRepository,
        IBlobStorageService blobStorageService,
        ILogger<AttachmentService> logger)
    {
        _noteRepository = noteRepository;
        _attachmentRepository = attachmentRepository;
        _blobStorageService = blobStorageService;
        _logger = logger;
    }

    public async Task<AttachmentResponse> UploadAsync(
        Guid noteId,
        Stream fileStream,
        string originalFileName,
        string contentType,
        string uploadedBy,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), noteId);

        EnforceOwnership(note.OwnerId, uploadedBy, isAdmin);

        // Validate content type against allow-list
        if (!AllowedContentTypes.Contains(contentType))
            throw new ValidationException("ContentType",
                $"File type '{contentType}' is not allowed. Permitted types: {string.Join(", ", AllowedContentTypes)}");

        // Validate file size — read up to MaxFileSizeBytes + 1 to detect oversized files
        // without loading the entire stream into memory unnecessarily.
        if (fileStream.CanSeek && fileStream.Length > MaxFileSizeBytes)
            throw new ValidationException("File", $"File exceeds the maximum allowed size of 10 MB.");

        // Magic-byte validation — read the first 8 bytes then reset the stream
        var header = new byte[8];
        int bytesRead = await fileStream.ReadAsync(header, 0, header.Length, cancellationToken);

        ValidateMagicBytes(contentType, header, bytesRead);

        if (fileStream.CanSeek)
            fileStream.Seek(0, SeekOrigin.Begin);
        else
            throw new ValidationException("File", "File stream must be seekable for upload.");

        // Construct blob name: {ownerId}/{noteId}/{newGuid}_{sanitizedFileName}
        var sanitized = SanitizeFileName(originalFileName);
        var blobName = $"{note.OwnerId}/{noteId}/{Guid.NewGuid()}_{sanitized}";

        var uploadResult = await _blobStorageService.UploadAsync(blobName, fileStream, contentType, cancellationToken);

        var attachment = new NoteAttachment
        {
            Id = Guid.NewGuid(),
            NoteId = noteId,
            BlobName = uploadResult.BlobName,
            OriginalFileName = originalFileName,
            ContentType = contentType,
            SizeBytes = uploadResult.SizeBytes,
            UploadedAt = DateTime.UtcNow,
            UploadedBy = uploadedBy
        };

        var saved = await _attachmentRepository.AddAsync(attachment, cancellationToken);
        _logger.LogInformation("Attachment {AttachmentId} uploaded for note {NoteId} by {UploadedBy}", saved.Id, noteId, uploadedBy);
        return MapToResponse(saved);
    }

    public async Task<IReadOnlyList<AttachmentResponse>> ListAsync(
        Guid noteId,
        string callerId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), noteId);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        var attachments = await _attachmentRepository.GetByNoteIdAsync(noteId, cancellationToken);
        return attachments.Select(MapToResponse).ToList();
    }

    public async Task<AttachmentDownloadResponse> GetDownloadUrlAsync(
        Guid noteId,
        Guid attachmentId,
        string callerId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), noteId);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        var attachment = await _attachmentRepository.GetByIdAsync(attachmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(NoteAttachment), attachmentId);

        if (attachment.NoteId != noteId)
            throw new ForbiddenException("Attachment does not belong to the specified note.");

        var expiry = TimeSpan.FromMinutes(15);
        var sasUrl = await _blobStorageService.GenerateSasUrlAsync(attachment.BlobName, expiry, cancellationToken);

        return new AttachmentDownloadResponse
        {
            AttachmentId = attachmentId,
            OriginalFileName = attachment.OriginalFileName,
            SasUrl = sasUrl,
            ExpiresAt = DateTimeOffset.UtcNow.Add(expiry)
        };
    }

    public async Task DeleteAsync(
        Guid noteId,
        Guid attachmentId,
        string callerId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken)
            ?? throw new NotFoundException(nameof(Note), noteId);

        EnforceOwnership(note.OwnerId, callerId, isAdmin);

        var attachment = await _attachmentRepository.GetByIdAsync(attachmentId, cancellationToken)
            ?? throw new NotFoundException(nameof(NoteAttachment), attachmentId);

        if (attachment.NoteId != noteId)
            throw new ForbiddenException("Attachment does not belong to the specified note.");

        await _blobStorageService.DeleteAsync(attachment.BlobName, cancellationToken);
        await _attachmentRepository.DeleteAsync(attachmentId, cancellationToken);
        _logger.LogInformation("Attachment {AttachmentId} deleted from note {NoteId} by {CallerId}", attachmentId, noteId, callerId);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static void EnforceOwnership(string ownerId, string callerId, bool isAdmin)
    {
        if (!isAdmin && !string.Equals(ownerId, callerId, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("You do not have access to this note.");
    }

    private static void ValidateMagicBytes(string contentType, byte[] header, int bytesRead)
    {
        if (bytesRead < 4)
            return; // Too short to validate; let the storage layer handle it

        if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            // PDF magic bytes: %PDF  (0x25 0x50 0x44 0x46)
            if (!(header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46))
                throw new ValidationException("File", "File content does not match the declared PDF content type.");
        }
        else if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            // PNG magic bytes: 0x89 0x50 0x4E 0x47 0x0D 0x0A 0x1A 0x0A
            if (bytesRead < 8 ||
                !(header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                  header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A))
                throw new ValidationException("File", "File content does not match the declared PNG content type.");
        }
        else if (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            // JPEG magic bytes: 0xFF 0xD8 0xFF
            if (!(header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF))
                throw new ValidationException("File", "File content does not match the declared JPEG content type.");
        }
        // text/plain, text/markdown, and .docx do not have universally reliable magic bytes
        // that can be checked without false positives; content-type allow-list is sufficient.
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = string.Concat(fileName.Select(c => invalid.Contains(c) ? '_' : c));
        return sanitized.Replace(' ', '_');
    }

    private static AttachmentResponse MapToResponse(NoteAttachment a) => new()
    {
        Id = a.Id,
        NoteId = a.NoteId,
        BlobName = a.BlobName,
        OriginalFileName = a.OriginalFileName,
        ContentType = a.ContentType,
        SizeBytes = a.SizeBytes,
        ExtractedText = a.ExtractedText,
        BlobSummary = a.BlobSummary,
        UploadedAt = a.UploadedAt,
        UploadedBy = a.UploadedBy
    };
}
