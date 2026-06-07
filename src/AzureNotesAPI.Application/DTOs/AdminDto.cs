namespace AzureNotesAPI.Application.DTOs;

public class AdminStatsResponse
{
    public int TotalNoteCount { get; set; }
    public int TotalAttachmentCount { get; set; }
    public long TotalStorageBytes { get; set; }
    public int TotalAISummarizationCalls { get; set; }
}
