namespace AzureNotesAPI.Application.Interfaces;

public interface IAIService
{
    Task<string> SummarizeAsync(string content, CancellationToken cancellationToken = default);
    Task<List<string>> GenerateTagsAsync(string content, CancellationToken cancellationToken = default);
    Task<string> AnswerQuestionAsync(string noteContent, string question, CancellationToken cancellationToken = default);
    Task<float[]> GenerateEmbeddingAsync(string content, CancellationToken cancellationToken = default);
}
