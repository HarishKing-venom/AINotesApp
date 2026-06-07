using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Domain.ValueObjects;

namespace AzureNotesAPI.Application.Interfaces;

public interface IAdminService
{
    Task<PagedResult<NoteResponse>> GetAllNotesAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<AdminStatsResponse> GetStatsAsync(CancellationToken cancellationToken = default);
}
