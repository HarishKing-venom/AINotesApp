namespace AzureNotesAPI.Application.DTOs;

public class AttachmentResponse
{
    public Guid Id { get; set; }
    public Guid NoteId { get; set; }
    public string BlobName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? ExtractedText { get; set; }
    public string? BlobSummary { get; set; }
    public DateTime UploadedAt { get; set; }
    public string UploadedBy { get; set; } = string.Empty;
}

public class AttachmentDownloadResponse
{
    public Guid AttachmentId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string SasUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
