using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Interfaces;
using Microsoft.ApplicationInsights;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace AzureNotesFunc.Functions;

public class PurgeDeletedNotes
{
    private readonly INoteRepository _noteRepository;
    private readonly IBlobStorageService _blobStorageService;
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<PurgeDeletedNotes> _logger;

    public PurgeDeletedNotes(
        INoteRepository noteRepository,
        IBlobStorageService blobStorageService,
        TelemetryClient telemetryClient,
        ILogger<PurgeDeletedNotes> logger)
    {
        _noteRepository = noteRepository;
        _blobStorageService = blobStorageService;
        _telemetryClient = telemetryClient;
        _logger = logger;
    }

    // Runs at 2 AM UTC every day
    [Function(nameof(PurgeDeletedNotes))]
    public async Task Run(
        [TimerTrigger("0 0 2 * * *")] TimerInfo timerInfo,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("PurgeDeletedNotes triggered at {Time}", DateTime.UtcNow);

        var cutoff = DateTime.UtcNow.AddDays(-30);

        // Load notes that will be hard-deleted so we can remove their blobs first
        var allSoftDeleted = await _noteRepository.GetAllAsync(1, int.MaxValue, cancellationToken);
        var toDelete = allSoftDeleted.Items
            .Where(n => n.IsDeleted && n.DeletedAt.HasValue && n.DeletedAt.Value < cutoff)
            .ToList();

        int purgedBlobs = 0;
        foreach (var note in toDelete)
        {
            // List all blobs under this note's prefix: {ownerId}/{noteId}/
            var prefix = $"{note.OwnerId}/{note.Id}/";
            try
            {
                var blobNames = await _blobStorageService.ListBlobsByPrefixAsync(prefix, cancellationToken);
                foreach (var blobName in blobNames)
                {
                    await _blobStorageService.DeleteAsync(blobName, cancellationToken);
                    purgedBlobs++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete blobs for note {NoteId} under prefix {Prefix}", note.Id, prefix);
            }
        }

        // Hard-delete the database records
        int purgedNotes = await _noteRepository.HardDeleteOlderThanAsync(cutoff, cancellationToken);

        _telemetryClient.TrackMetric("PurgedNotesCount", purgedNotes);
        _telemetryClient.TrackMetric("PurgedBlobsCount", purgedBlobs);

        _logger.LogInformation(
            "PurgeDeletedNotes complete: {PurgedNotes} notes and {PurgedBlobs} blobs deleted",
            purgedNotes, purgedBlobs);
    }
}
