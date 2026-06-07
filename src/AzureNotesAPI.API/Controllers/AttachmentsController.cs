using System.Security.Claims;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AzureNotesAPI.API.Controllers;

[ApiController]
[Route("api/notes/{noteId:guid}/attachments")]
[Authorize]
public class AttachmentsController : ControllerBase
{
    private readonly IAttachmentService _attachmentService;

    public AttachmentsController(IAttachmentService attachmentService)
    {
        _attachmentService = attachmentService;
    }

    [HttpGet]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> ListAttachments(Guid noteId, CancellationToken cancellationToken = default)
    {
        var attachments = await _attachmentService.ListAsync(noteId, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(attachments);
    }

    [HttpPost]
    [Authorize(Policy = "CanWrite")]
    [RequestSizeLimit(10 * 1024 * 1024 + 4096)] // 10 MB + small overhead for multipart boundary
    public async Task<IActionResult> UploadAttachment(
        Guid noteId,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "No file was provided or the file is empty." });

        await using var stream = file.OpenReadStream();
        var attachment = await _attachmentService.UploadAsync(
            noteId,
            stream,
            file.FileName,
            file.ContentType,
            GetCallerId(),
            IsAdmin(),
            cancellationToken);

        return CreatedAtAction(nameof(ListAttachments), new { noteId }, attachment);
    }

    [HttpGet("{attachmentId:guid}/download")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetDownloadUrl(
        Guid noteId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var result = await _attachmentService.GetDownloadUrlAsync(noteId, attachmentId, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{attachmentId:guid}")]
    [Authorize(Policy = "CanWrite")]
    public async Task<IActionResult> DeleteAttachment(
        Guid noteId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        await _attachmentService.DeleteAsync(noteId, attachmentId, GetCallerId(), IsAdmin(), cancellationToken);
        return NoContent();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private string GetCallerId()
    {
        return User.FindFirstValue("oid")
            ?? User.FindFirstValue("http://schemas.microsoft.com/identity/claims/objectidentifier")
            ?? throw new UnauthorizedAccessException("Unable to determine caller identity.");
    }

    private bool IsAdmin()
    {
        return User.HasClaim("roles", "Notes.Admin");
    }
}
