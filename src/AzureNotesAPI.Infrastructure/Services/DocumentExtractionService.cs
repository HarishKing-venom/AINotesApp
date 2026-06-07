using System.Text;
using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Identity;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Infrastructure.Services;

public class DocumentExtractionService : IDocumentExtractionService
{
    private readonly DocumentIntelligenceClient _client;
    private readonly ILogger<DocumentExtractionService> _logger;

    public DocumentExtractionService(
        IConfiguration configuration,
        ILogger<DocumentExtractionService> logger)
    {
        _logger = logger;

        var endpoint = configuration["DocumentIntelligence:Endpoint"]
            ?? throw new InvalidOperationException("DocumentIntelligence:Endpoint is not configured.");

        _client = new DocumentIntelligenceClient(new Uri(endpoint), new DefaultAzureCredential());
    }

    public async Task<string?> ExtractTextAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        // Plain text and markdown: read directly without calling Document Intelligence
        if (contentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase) ||
            contentType.Equals("text/markdown", StringComparison.OrdinalIgnoreCase))
        {
            using var reader = new StreamReader(content, Encoding.UTF8, leaveOpen: true);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        // PDF and images: route through Document Intelligence prebuilt-read model
        if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) ||
            contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase) ||
            contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return await ExtractViaDocumentIntelligenceAsync(content, cancellationToken);
        }

        // Unsupported type
        _logger.LogWarning("Document extraction not supported for content type: {ContentType}", contentType);
        return null;
    }

    private async Task<string> ExtractViaDocumentIntelligenceAsync(Stream content, CancellationToken cancellationToken)
    {
        // Read stream into BinaryData for the SDK
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        var binaryData = BinaryData.FromBytes(ms.ToArray());

        var options = new AnalyzeDocumentOptions("prebuilt-read", binaryData);

        var operation = await _client.AnalyzeDocumentAsync(
            WaitUntil.Completed,
            options,
            cancellationToken);

        var result = operation.Value;

        var sb = new StringBuilder();
        foreach (var page in result.Pages)
        {
            if (page.Lines is not null)
            {
                foreach (var line in page.Lines)
                {
                    sb.AppendLine(line.Content);
                }
            }
            sb.AppendLine(); // double newline between pages
        }

        return sb.ToString().TrimEnd();
    }
}
