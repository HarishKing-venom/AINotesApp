using System.Threading.RateLimiting;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.RateLimiting;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using AzureNotesAPI.API.Middleware;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Application.Services;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Infrastructure.Data;
using AzureNotesAPI.Infrastructure.Repositories;
using AzureNotesAPI.API;
using AzureNotesAPI.Infrastructure.Services;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Key Vault
var keyVaultName = builder.Configuration["KeyVaultName"]
    ?? throw new InvalidOperationException("KeyVaultName is not set in configuration.");

var keyVaultUri = new Uri($"https://{keyVaultName}.vault.azure.net/");
var azureCredential = new DefaultAzureCredential();

builder.Configuration.AddAzureKeyVault(
    new SecretClient(keyVaultUri, azureCredential),
    new KeyVaultSecretManager());

// 2. Azure AD Authentication
builder.Services.AddMicrosoftIdentityWebApiAuthentication(builder.Configuration, "AzureAd");

// 3. Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireClaim("roles", "Notes.Admin"));

    options.AddPolicy("CanWrite", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim("roles", "Notes.Admin") ||
            ctx.User.HasClaim("roles", "Notes.Write")));

    options.AddPolicy("CanRead", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim("roles", "Notes.Admin") ||
            ctx.User.HasClaim("roles", "Notes.Write") ||
            ctx.User.HasClaim("roles", "Notes.Read")));
});

// 4. Application Insights
builder.Services.AddApplicationInsightsTelemetry(options =>
{
    options.ConnectionString = builder.Configuration["ApplicationInsights:ConnectionString"];
    options.EnableAdaptiveSampling = builder.Configuration.GetValue<bool>("ApplicationInsights:EnableAdaptiveSampling", true);
    options.EnableDependencyTrackingTelemetryModule = builder.Configuration.GetValue<bool>("ApplicationInsights:EnableDependencyTrackingTelemetryModule", true);
});
builder.Services.AddSingleton<ITelemetryInitializer, NotesTelemetryInitializer>();
builder.Services.AddHttpContextAccessor();

// 5. EF Core
builder.Services.AddDbContext<NotesDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("SqlDatabase")));

// 6. Azure Service Singletons
builder.Services.AddSingleton<IBlobStorageService, BlobStorageService>();
builder.Services.AddSingleton<IAIService, OpenAIService>();
builder.Services.AddSingleton<IAISummarizationQueue, AISummarizationQueueService>();
builder.Services.AddSingleton<IDocumentExtractionService, DocumentExtractionService>();

// 7. Repositories (Scoped)
builder.Services.AddScoped<INoteRepository, NoteRepository>();
builder.Services.AddScoped<IAttachmentRepository, AttachmentRepository>();

// 8. Application Services (Scoped)
builder.Services.AddScoped<INoteService, NoteService>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();
builder.Services.AddScoped<IAdminService, AdminService>();

// 10. Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("ai-policy", limiterOptions =>
    {
        limiterOptions.PermitLimit = 10;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiterOptions.QueueLimit = 0;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// 11. Health Checks
builder.Services.AddHealthChecks()
    .AddSqlServer(
        connectionString: builder.Configuration.GetConnectionString("SqlDatabase") ?? string.Empty,
        name: "sql-server",
        tags: new[] { "db", "sql" })
    .AddAzureBlobStorage(
        clientFactory: _ =>
        {
            var accountName = builder.Configuration["AzureStorage:AccountName"] ?? string.Empty;
            return new Azure.Storage.Blobs.BlobServiceClient(
                new Uri($"https://{accountName}.blob.core.windows.net"),
                new DefaultAzureCredential());
        },
        optionsFactory: _ => new HealthChecks.Azure.Storage.Blobs.AzureBlobStorageHealthCheckOptions
        {
            ContainerName = "note-attachments"
        },
        name: "blob-storage",
        tags: new[] { "storage", "azure" });

// 12. Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AzureNotesAPI",
        Version = "v1",
        Description = "AI-powered Notes API with Azure integrations"
    });

    var tenantId = builder.Configuration["AzureAd:TenantId"] ?? "common";
    var clientId = builder.Configuration["AzureAd:ClientId"] ?? string.Empty;

    options.AddSecurityDefinition("oauth2", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.OAuth2,
        Flows = new OpenApiOAuthFlows
        {
            AuthorizationCode = new OpenApiOAuthFlow
            {
                AuthorizationUrl = new Uri($"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/authorize"),
                TokenUrl = new Uri($"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token"),
                Scopes = new Dictionary<string, string>
                {
                    [$"api://{clientId}/Notes.Read"] = "Read notes"
                }
            }
        }
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "oauth2" }
            },
            new[] { $"api://{clientId}/Notes.Read" }
        }
    });
});

builder.Services.AddControllers();

var app = builder.Build();

app.UseHttpsRedirection();
app.UseHsts();
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "AzureNotesAPI v1");
        options.OAuthClientId(builder.Configuration["AzureAd:ClientId"]);
        options.OAuthUsePkce();
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
