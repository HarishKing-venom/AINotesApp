using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.AspNetCore.Http;

namespace AzureNotesAPI.API;

public class NotesTelemetryInitializer : ITelemetryInitializer
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public NotesTelemetryInitializer(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public void Initialize(ITelemetry telemetry)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null) return;

        var user = context.User;
        if (user?.Identity?.IsAuthenticated == true)
        {
            // Azure AD Object ID claim
            var oid = user.FindFirst("oid")?.Value
                   ?? user.FindFirst("http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value;

            if (!string.IsNullOrEmpty(oid))
                telemetry.Context.User.Id = oid;

            // Tenant ID claim
            var tid = user.FindFirst("tid")?.Value
                   ?? user.FindFirst("http://schemas.microsoft.com/identity/claims/tenantid")?.Value;

            if (!string.IsNullOrEmpty(tid))
                telemetry.Context.GlobalProperties["TenantId"] = tid;
        }

        // Note ID from route values
        var routeValues = context.Request.RouteValues;
        if (routeValues.TryGetValue("id", out var idValue) && idValue is not null)
            telemetry.Context.GlobalProperties["NoteId"] = idValue.ToString()!;
        else if (routeValues.TryGetValue("noteId", out var noteIdValue) && noteIdValue is not null)
            telemetry.Context.GlobalProperties["NoteId"] = noteIdValue.ToString()!;
    }
}
