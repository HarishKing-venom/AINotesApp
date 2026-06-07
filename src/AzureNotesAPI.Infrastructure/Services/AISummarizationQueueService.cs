using System.Text;
using System.Text.Json;
using Azure.Identity;
using Azure.Storage.Queues;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Infrastructure.Services;

public class AISummarizationQueueService : IAISummarizationQueue
{
    private const string QueueName = "ai-summarization-queue";

    private readonly QueueClient _queueClient;
    private readonly ILogger<AISummarizationQueueService> _logger;

    public AISummarizationQueueService(
        IConfiguration configuration,
        ILogger<AISummarizationQueueService> logger)
    {
        _logger = logger;

        var accountName = configuration["AzureStorage:AccountName"]
            ?? throw new InvalidOperationException("AzureStorage:AccountName is not configured.");

        var queueUri = new Uri($"https://{accountName}.queue.core.windows.net/{QueueName}");
        _queueClient = new QueueClient(queueUri, new DefaultAzureCredential());
    }

    public async Task EnqueueAsync(Guid noteId, string content, CancellationToken cancellationToken = default)
    {
        var payload = new { NoteId = noteId, Content = content };
        var json = JsonSerializer.Serialize(payload);
        var base64Message = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

        await _queueClient.SendMessageAsync(base64Message, cancellationToken);
        _logger.LogInformation("Note {NoteId} enqueued for AI summarization", noteId);
    }
}
