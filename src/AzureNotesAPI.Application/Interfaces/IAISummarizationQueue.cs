namespace AzureNotesAPI.Application.Interfaces;

public interface IAISummarizationQueue
{
    Task EnqueueAsync(Guid noteId, string content, CancellationToken cancellationToken = default);
}
