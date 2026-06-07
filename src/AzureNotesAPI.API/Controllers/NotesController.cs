using System.Security.Claims;
using AzureNotesAPI.Application.DTOs;
using AzureNotesAPI.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AzureNotesAPI.API.Controllers;

[ApiController]
[Route("api/notes")]
[Authorize]
public class NotesController : ControllerBase
{
    private readonly INoteService _noteService;

    public NotesController(INoteService noteService)
    {
        _noteService = noteService;
    }

    [HttpGet]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetNotes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var ownerId = GetCallerId();
        var result = await _noteService.GetPagedAsync(ownerId, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetNote(Guid id, CancellationToken cancellationToken = default)
    {
        var note = await _noteService.GetByIdAsync(id, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(note);
    }

    [HttpPost]
    [Authorize(Policy = "CanWrite")]
    public async Task<IActionResult> CreateNote(
        [FromBody] CreateNoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await _noteService.CreateAsync(request, GetCallerId(), cancellationToken);
        return CreatedAtAction(nameof(GetNote), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "CanWrite")]
    public async Task<IActionResult> UpdateNote(
        Guid id,
        [FromBody] UpdateNoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await _noteService.UpdateAsync(id, request, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "CanWrite")]
    public async Task<IActionResult> DeleteNote(Guid id, CancellationToken cancellationToken = default)
    {
        await _noteService.SoftDeleteAsync(id, GetCallerId(), IsAdmin(), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/summarize")]
    [Authorize(Policy = "CanWrite")]
    [EnableRateLimiting("ai-policy")]
    public async Task<IActionResult> Summarize(
        Guid id,
        [FromQuery] bool async = false,
        CancellationToken cancellationToken = default)
    {
        if (async)
        {
            await _noteService.EnqueueSummarizationAsync(id, GetCallerId(), IsAdmin(), cancellationToken);
            return Accepted(new { message = "Summarization enqueued.", noteId = id });
        }

        var updated = await _noteService.SummarizeAsync(id, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/ask")]
    [Authorize(Policy = "CanRead")]
    [EnableRateLimiting("ai-policy")]
    public async Task<IActionResult> AskQuestion(
        Guid id,
        [FromBody] AskQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        var answer = await _noteService.AskQuestionAsync(id, request.Question, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(answer);
    }

    [HttpGet("{id:guid}/tags")]
    [Authorize(Policy = "CanRead")]
    public async Task<IActionResult> GetTags(Guid id, CancellationToken cancellationToken = default)
    {
        var tags = await _noteService.GetTagsAsync(id, GetCallerId(), IsAdmin(), cancellationToken);
        return Ok(tags);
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
