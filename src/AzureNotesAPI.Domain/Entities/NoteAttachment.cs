namespace AzureNotesAPI.Domain.Entities;

public class NoteAttachment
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
    public Note Note { get; set; } = null!;
}
