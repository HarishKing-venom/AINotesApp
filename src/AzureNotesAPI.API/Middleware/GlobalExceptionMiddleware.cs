using System.Net;
using AzureNotesAPI.Domain.Exceptions;
using Microsoft.ApplicationInsights;
using Microsoft.AspNetCore.Mvc;

namespace AzureNotesAPI.API.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly TelemetryClient _telemetryClient;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        TelemetryClient telemetryClient,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _telemetryClient = telemetryClient;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var properties = new Dictionary<string, string>
        {
            ["RequestPath"] = context.Request.Path,
            ["RequestMethod"] = context.Request.Method,
            ["UserId"] = context.User?.FindFirst("oid")?.Value ?? "anonymous"
        };

        _telemetryClient.TrackException(exception, properties);
        _logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

        var (statusCode, title) = exception switch
        {
            NotFoundException => (HttpStatusCode.NotFound, "Resource Not Found"),
            ForbiddenException => (HttpStatusCode.Forbidden, "Access Denied"),
            Domain.Exceptions.ValidationException => (HttpStatusCode.UnprocessableEntity, "Validation Failed"),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred")
        };

        var problem = new ProblemDetails
        {
            Status = (int)statusCode,
            Title = title,
            Detail = exception.Message,
            Instance = context.Request.Path
        };

        // Never expose stack traces outside Development
        if (_environment.IsDevelopment() && statusCode == HttpStatusCode.InternalServerError)
        {
            problem.Extensions["stackTrace"] = exception.StackTrace;
        }

        if (exception is Domain.Exceptions.ValidationException ve)
        {
            problem.Extensions["errors"] = ve.Errors;
        }

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }
}
