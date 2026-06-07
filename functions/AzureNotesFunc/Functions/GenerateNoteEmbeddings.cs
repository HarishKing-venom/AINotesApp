using System.Net;
using System.Text.Json;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Interfaces;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace AzureNotesFunc.Functions;

public class GenerateNoteEmbeddings
{
    private readonly INoteRepository _noteRepository;
    private readonly IAIService _aiService;
    private readonly ILogger<GenerateNoteEmbeddings> _logger;

    public GenerateNoteEmbeddings(
        INoteRepository noteRepository,
        IAIService aiService,
        ILogger<GenerateNoteEmbeddings> logger)
    {
        _noteRepository = noteRepository;
        _aiService = aiService;
        _logger = logger;
    }

    [Function(nameof(GenerateNoteEmbeddings))]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "embeddings/{noteId}")] HttpRequestData req,
        string noteId,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(noteId, out var noteGuid))
        {
            var badRequest = req.CreateResponse(HttpStatusCode.BadRequest);
            await badRequest.WriteStringAsync("noteId must be a valid GUID.", cancellationToken);
            return badRequest;
        }

        var note = await _noteRepository.GetByIdAsync(noteGuid, cancellationToken);
        if (note is null)
        {
            var notFound = req.CreateResponse(HttpStatusCode.NotFound);
            await notFound.WriteStringAsync($"Note '{noteGuid}' not found.", cancellationToken);
            return notFound;
        }

        float[] embedding;
        try
        {
            embedding = await _aiService.GenerateEmbeddingAsync(note.Content, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Embedding generation failed for note {NoteId}", noteGuid);
            var error = req.CreateResponse(HttpStatusCode.InternalServerError);
            await error.WriteStringAsync("Embedding generation failed.", cancellationToken);
            return error;
        }

        var result = new
        {
            NoteId = noteGuid,
            Embedding = embedding,
            Dimensions = embedding.Length
        };

        var response = req.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", "application/json");
        await response.WriteStringAsync(JsonSerializer.Serialize(result), cancellationToken);

        _logger.LogInformation("Generated {Dimensions}-dim embedding for note {NoteId}", embedding.Length, noteGuid);
        return response;
    }
}
