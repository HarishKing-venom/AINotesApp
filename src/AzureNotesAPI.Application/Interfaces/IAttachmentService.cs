using AzureNotesAPI.Application.DTOs;

namespace AzureNotesAPI.Application.Interfaces;

public interface IAttachmentService
{
    Task<AttachmentResponse> UploadAsync(Guid noteId, Stream fileStream, string originalFileName, string contentType, string uploadedBy, bool isAdmin, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttachmentResponse>> ListAsync(Guid noteId, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<AttachmentDownloadResponse> GetDownloadUrlAsync(Guid noteId, Guid attachmentId, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid noteId, Guid attachmentId, string callerId, bool isAdmin, CancellationToken cancellationToken = default);
}
