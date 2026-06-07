namespace AzureNotesAPI.Domain.Entities;

public class Note
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? AISummary { get; set; }
    public List<string> AITags { get; set; } = new();
    public string OwnerId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public ICollection<NoteAttachment> Attachments { get; set; } = new List<NoteAttachment>();
}
