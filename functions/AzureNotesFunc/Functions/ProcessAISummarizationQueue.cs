using System.Text;
using System.Text.Json;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Interfaces;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace AzureNotesFunc.Functions;

public class ProcessAISummarizationQueue
{
    private readonly INoteRepository _noteRepository;
    private readonly IAIService _aiService;
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<ProcessAISummarizationQueue> _logger;

    public ProcessAISummarizationQueue(
        INoteRepository noteRepository,
        IAIService aiService,
        TelemetryClient telemetryClient,
        ILogger<ProcessAISummarizationQueue> logger)
    {
        _noteRepository = noteRepository;
        _aiService = aiService;
        _telemetryClient = telemetryClient;
        _logger = logger;
    }

    [Function(nameof(ProcessAISummarizationQueue))]
    public async Task Run(
        [QueueTrigger("ai-summarization-queue", Connection = "AzureWebJobsStorage")] string messageBase64,
        CancellationToken cancellationToken)
    {
        // Decode base64 → UTF-8 JSON → { NoteId, Content }
        byte[] jsonBytes;
        try
        {
            jsonBytes = Convert.FromBase64String(messageBase64);
        }
        catch (FormatException ex)
        {
            _logger.LogError(ex, "Queue message is not valid base64. Discarding.");
            return;
        }

        var json = Encoding.UTF8.GetString(jsonBytes);

        Guid noteId;
        string content;
        try
        {
            using var doc = JsonDocument.Parse(json);
            noteId = doc.RootElement.GetProperty("NoteId").GetGuid();
            content = doc.RootElement.GetProperty("Content").GetString()
                ?? throw new InvalidOperationException("Content is null in queue message.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deserialize queue message: {Json}", json);
            return;
        }

        _logger.LogInformation("Processing async summarization for note {NoteId}", noteId);

        // Summarize and generate tags in parallel
        var summaryTask = _aiService.SummarizeAsync(content, cancellationToken);
        var tagsTask = _aiService.GenerateTagsAsync(content, cancellationToken);
        await Task.WhenAll(summaryTask, tagsTask);

        var summary = await summaryTask;
        var tags = await tagsTask;

        // Persist results
        var note = await _noteRepository.GetByIdAsync(noteId, cancellationToken);
        if (note is null)
        {
            _logger.LogWarning("Note {NoteId} not found. Discarding summarization result.", noteId);
            return;
        }

        note.AISummary = summary;
        note.AITags = tags;
        note.UpdatedAt = DateTime.UtcNow;
        await _noteRepository.UpdateAsync(note, cancellationToken);

        _telemetryClient.TrackEvent("AsyncSummarizationCompleted", new Dictionary<string, string>
        {
            ["NoteId"] = noteId.ToString(),
            ["SummaryLength"] = summary.Length.ToString()
        });

        _logger.LogInformation("Async summarization complete for note {NoteId}: {SummaryLength} chars", noteId, summary.Length);
    }
}
