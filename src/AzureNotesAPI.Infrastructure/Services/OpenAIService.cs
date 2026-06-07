using System.Diagnostics;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.ApplicationInsights;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace AzureNotesAPI.Infrastructure.Services;

public class OpenAIService : IAIService
{
    private readonly AzureOpenAIClient _client;
    private readonly string _chatDeployment;
    private readonly string _embeddingDeployment;
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<OpenAIService> _logger;

    public OpenAIService(
        IConfiguration configuration,
        TelemetryClient telemetryClient,
        ILogger<OpenAIService> logger)
    {
        _telemetryClient = telemetryClient;
        _logger = logger;

        var endpoint = configuration["AzureOpenAI:Endpoint"]
            ?? throw new InvalidOperationException("AzureOpenAI:Endpoint is not configured.");

        _chatDeployment = configuration["AzureOpenAI:ChatDeployment"] ?? "gpt-4o";
        _embeddingDeployment = configuration["AzureOpenAI:EmbeddingDeployment"] ?? "text-embedding-3-small";

        _client = new AzureOpenAIClient(new Uri(endpoint), new DefaultAzureCredential());
    }

    public async Task<string> SummarizeAsync(string content, CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var chatClient = _client.GetChatClient(_chatDeployment);

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("You are a helpful assistant. Summarize the following note content in 2-3 concise sentences. Return only the summary text with no preamble."),
                new UserChatMessage(content)
            };

            var response = await chatClient.CompleteChatAsync(messages, cancellationToken: cancellationToken);
            var summary = response.Value.Content[0].Text;

            sw.Stop();
            _telemetryClient.TrackMetric("NoteSummarizationDurationMs", sw.ElapsedMilliseconds);
            _telemetryClient.TrackEvent("NoteAISummarized");

            return summary;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _telemetryClient.TrackEvent("AISummarizationFailed", new Dictionary<string, string>
            {
                ["ErrorMessage"] = ex.Message
            });
            _logger.LogError(ex, "AI summarization failed");
            throw;
        }
    }

    public async Task<List<string>> GenerateTagsAsync(string content, CancellationToken cancellationToken = default)
    {
        try
        {
            var chatClient = _client.GetChatClient(_chatDeployment);

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(
                    "You are a tagging assistant. Analyze the following note content and return exactly a JSON array of 3 to 5 relevant lowercase tag strings. " +
                    "Return only the JSON array — no preamble, no explanation, no markdown fences."),
                new UserChatMessage(content)
            };

            var response = await chatClient.CompleteChatAsync(messages, cancellationToken: cancellationToken);
            var raw = response.Value.Content[0].Text.Trim();

            var tags = JsonSerializer.Deserialize<List<string>>(raw)
                ?? new List<string>();

            return tags;
        }
        catch (Exception ex)
        {
            _telemetryClient.TrackEvent("AISummarizationFailed", new Dictionary<string, string>
            {
                ["ErrorMessage"] = ex.Message
            });
            _logger.LogError(ex, "AI tag generation failed");
            throw;
        }
    }

    public async Task<string> AnswerQuestionAsync(string noteContent, string question, CancellationToken cancellationToken = default)
    {
        try
        {
            var chatClient = _client.GetChatClient(_chatDeployment);

            var systemPrompt =
                "You are a helpful assistant. Answer the user's question based solely on the note content provided below. " +
                "If the answer cannot be determined from the note content, say so clearly.\n\n" +
                $"Note content:\n{noteContent}";

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(question)
            };

            var response = await chatClient.CompleteChatAsync(messages, cancellationToken: cancellationToken);
            return response.Value.Content[0].Text;
        }
        catch (Exception ex)
        {
            _telemetryClient.TrackEvent("AISummarizationFailed", new Dictionary<string, string>
            {
                ["ErrorMessage"] = ex.Message
            });
            _logger.LogError(ex, "AI question answering failed");
            throw;
        }
    }

    public async Task<float[]> GenerateEmbeddingAsync(string content, CancellationToken cancellationToken = default)
    {
        try
        {
            var embeddingClient = _client.GetEmbeddingClient(_embeddingDeployment);
            var response = await embeddingClient.GenerateEmbeddingAsync(content, cancellationToken: cancellationToken);
            return response.Value.ToFloats().ToArray();
        }
        catch (Exception ex)
        {
            _telemetryClient.TrackEvent("AISummarizationFailed", new Dictionary<string, string>
            {
                ["ErrorMessage"] = ex.Message
            });
            _logger.LogError(ex, "AI embedding generation failed");
            throw;
        }
    }
}
