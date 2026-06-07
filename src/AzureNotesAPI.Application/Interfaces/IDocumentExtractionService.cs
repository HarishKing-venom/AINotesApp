namespace AzureNotesAPI.Application.Interfaces;

public interface IDocumentExtractionService
{
    Task<string?> ExtractTextAsync(Stream content, string contentType, CancellationToken cancellationToken = default);
}
