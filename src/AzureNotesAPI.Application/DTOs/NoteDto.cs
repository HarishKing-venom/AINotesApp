using System.ComponentModel.DataAnnotations;

namespace AzureNotesAPI.Application.DTOs;

public class CreateNoteRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(50000)]
    public string Content { get; set; } = string.Empty;
}

public class UpdateNoteRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(50000)]
    public string Content { get; set; } = string.Empty;
}

public class NoteResponse
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? AISummary { get; set; }
    public List<string> AITags { get; set; } = new();
    public string OwnerId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int AttachmentCount { get; set; }
}

public class AskQuestionRequest
{
    [Required]
    [MaxLength(1000)]
    public string Question { get; set; } = string.Empty;
}

public class AskQuestionResponse
{
    public Guid NoteId { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
}

public class NoteTagsResponse
{
    public Guid NoteId { get; set; }
    public List<string> Tags { get; set; } = new();
}
