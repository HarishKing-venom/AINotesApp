using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Interfaces;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace AzureNotesFunc.Functions;

public class ProcessNoteAttachment
{
    private readonly IBlobStorageService _blobStorageService;
    private readonly IDocumentExtractionService _documentExtractionService;
    private readonly IAIService _aiService;
    private readonly IAttachmentRepository _attachmentRepository;
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<ProcessNoteAttachment> _logger;

    public ProcessNoteAttachment(
        IBlobStorageService blobStorageService,
        IDocumentExtractionService documentExtractionService,
        IAIService aiService,
        IAttachmentRepository attachmentRepository,
        TelemetryClient telemetryClient,
        ILogger<ProcessNoteAttachment> logger)
    {
        _blobStorageService = blobStorageService;
        _documentExtractionService = documentExtractionService;
        _aiService = aiService;
        _attachmentRepository = attachmentRepository;
        _telemetryClient = telemetryClient;
        _logger = logger;
    }

    [Function(nameof(ProcessNoteAttachment))]
    public async Task Run(
        [BlobTrigger("note-attachments/{name}", Connection = "AzureWebJobsStorage")] Stream blobStream,
        string name,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing blob: {BlobName}", name);

        // Blob name convention: {ownerId}/{noteId}/{guid}_{originalFileName}
        // Parse noteId from the second path segment
        var segments = name.Split('/');
        if (segments.Length < 3)
        {
            _logger.LogWarning("Blob name '{BlobName}' does not match expected convention. Skipping.", name);
            return;
        }

        if (!Guid.TryParse(segments[1], out var noteId))
        {
            _logger.LogWarning("Could not parse noteId from blob path segment '{Segment}'. Skipping.", segments[1]);
            return;
        }

        // Derive content type from file extension
        var fileSegment = segments[2]; // {guid}_{originalFileName}
        var underscoreIdx = fileSegment.IndexOf('_');
        var originalFileName = underscoreIdx >= 0 ? fileSegment[(underscoreIdx + 1)..] : fileSegment;
        var contentType = GetContentTypeFromFileName(originalFileName);

        // Extract text
        string? extractedText = null;
        try
        {
            extractedText = await _documentExtractionService.ExtractTextAsync(blobStream, contentType, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Text extraction failed for blob {BlobName}", name);
        }

        if (extractedText is null)
        {
            _logger.LogWarning("No text extracted from blob {BlobName} (unsupported type or extraction error). Skipping AI summarization.", name);
            return;
        }

        // Summarize extracted text
        string? blobSummary = null;
        try
        {
            blobSummary = await _aiService.SummarizeAsync(extractedText, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI summarization failed for blob {BlobName}", name);
        }

        // Persist extracted text and summary back to the attachment record
        var attachment = await _attachmentRepository
            .GetByNoteIdAsync(noteId, cancellationToken)
            .ContinueWith(t => t.Result.FirstOrDefault(a => a.BlobName == name), cancellationToken);

        if (attachment is null)
        {
            _logger.LogWarning("No attachment record found for blob {BlobName}. Cannot persist extraction results.", name);
            return;
        }

        attachment.ExtractedText = extractedText;
        attachment.BlobSummary = blobSummary;
        await _attachmentRepository.UpdateAsync(attachment, cancellationToken);

        _telemetryClient.TrackEvent("AttachmentProcessed", new Dictionary<string, string>
        {
            ["NoteId"] = noteId.ToString(),
            ["BlobName"] = name,
            ["ExtractedTextLength"] = extractedText.Length.ToString()
        });

        _logger.LogInformation("Blob {BlobName} processed: {CharCount} chars extracted", name, extractedText.Length);
    }

    private static string GetContentTypeFromFileName(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".pdf" => "application/pdf",
            ".txt" => "text/plain",
            ".md" => "text/markdown",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream"
        };
    }
}
