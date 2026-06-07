using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.ApplicationInsights;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AzureNotesAPI.Infrastructure.Services;

public class BlobStorageService : IBlobStorageService
{
    private const string ContainerName = "note-attachments";

    private readonly BlobContainerClient _containerClient;
    private readonly BlobServiceClient _serviceClient;
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<BlobStorageService> _logger;

    public BlobStorageService(
        IConfiguration configuration,
        TelemetryClient telemetryClient,
        ILogger<BlobStorageService> logger)
    {
        _telemetryClient = telemetryClient;
        _logger = logger;

        var accountName = configuration["AzureStorage:AccountName"]
            ?? throw new InvalidOperationException("AzureStorage:AccountName is not configured.");

        var serviceUri = new Uri($"https://{accountName}.blob.core.windows.net");
        var credential = new DefaultAzureCredential();

        _serviceClient = new BlobServiceClient(serviceUri, credential);
        _containerClient = _serviceClient.GetBlobContainerClient(ContainerName);
    }

    public async Task<BlobUploadResult> UploadAsync(
        string blobName,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobName);

        var uploadOptions = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        };

        await blobClient.UploadAsync(content, uploadOptions, cancellationToken);

        var properties = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);
        long sizeBytes = properties.Value.ContentLength;
        string blobUrl = blobClient.Uri.ToString();

        _telemetryClient.TrackMetric("BlobUploadSizeBytes", sizeBytes);
        _telemetryClient.TrackEvent("AttachmentUploaded", new Dictionary<string, string>
        {
            ["BlobName"] = blobName
        });

        _logger.LogInformation("Blob uploaded: {BlobName} ({SizeBytes} bytes)", blobName, sizeBytes);
        return new BlobUploadResult(blobName, blobUrl, sizeBytes);
    }

    public async Task<Stream> DownloadAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobName);
        var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
        return response.Value.Content;
    }

    public async Task DeleteAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobName);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
        _logger.LogInformation("Blob deleted: {BlobName}", blobName);
    }

    public async Task<string> GenerateSasUrlAsync(
        string blobName,
        TimeSpan expiry,
        CancellationToken cancellationToken = default)
    {
        // User-delegation SAS requires a user delegation key from the service
        var expiresOn = DateTimeOffset.UtcNow.Add(expiry);
        var startsOn = DateTimeOffset.UtcNow.AddMinutes(-5); // small clock-skew buffer

        var userDelegationKey = await _serviceClient.GetUserDelegationKeyAsync(
            startsOn,
            expiresOn,
            cancellationToken);

        var blobClient = _containerClient.GetBlobClient(blobName);

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = ContainerName,
            BlobName = blobName,
            Resource = "b",
            StartsOn = startsOn,
            ExpiresOn = expiresOn
        };
        sasBuilder.SetPermissions(BlobSasPermissions.Read);

        var sasToken = sasBuilder.ToSasQueryParameters(
            userDelegationKey.Value,
            _serviceClient.AccountName);

        var sasUri = new UriBuilder(blobClient.Uri) { Query = sasToken.ToString() };
        return sasUri.Uri.ToString();
    }

    public async Task<IReadOnlyList<string>> ListBlobsByPrefixAsync(
        string prefix,
        CancellationToken cancellationToken = default)
    {
        var names = new List<string>();
        await foreach (var item in _containerClient.GetBlobsAsync(prefix: prefix, cancellationToken: cancellationToken))
        {
            names.Add(item.Name);
        }
        return names;
    }
}
