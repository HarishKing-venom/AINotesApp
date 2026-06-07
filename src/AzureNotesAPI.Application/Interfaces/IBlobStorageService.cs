namespace AzureNotesAPI.Application.Interfaces;

public record BlobUploadResult(string BlobName, string BlobUrl, long SizeBytes);

public interface IBlobStorageService
{
    Task<BlobUploadResult> UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default);
    Task<Stream> DownloadAsync(string blobName, CancellationToken cancellationToken = default);
    Task DeleteAsync(string blobName, CancellationToken cancellationToken = default);
    Task<string> GenerateSasUrlAsync(string blobName, TimeSpan expiry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ListBlobsByPrefixAsync(string prefix, CancellationToken cancellationToken = default);
}
