using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using AzureNotesAPI.Application.Interfaces;
using AzureNotesAPI.Domain.Interfaces;
using AzureNotesAPI.Infrastructure.Data;
using AzureNotesAPI.Infrastructure.Repositories;
using AzureNotesAPI.Infrastructure.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration((context, config) =>
    {
        // Build a temporary config to read KeyVaultName before Key Vault is wired
        var tempConfig = config.Build();
        var keyVaultName = tempConfig["KeyVaultName"];

        if (!string.IsNullOrWhiteSpace(keyVaultName))
        {
            var keyVaultUri = new Uri($"https://{keyVaultName}.vault.azure.net/");
            var credential = new DefaultAzureCredential();
            config.AddAzureKeyVault(
                new SecretClient(keyVaultUri, credential),
                new KeyVaultSecretManager());
        }
    })
    .ConfigureServices((context, services) =>
    {
        var configuration = context.Configuration;

        // Application Insights
        services.AddApplicationInsightsTelemetryWorkerService(options =>
        {
            options.ConnectionString = configuration["ApplicationInsights:ConnectionString"];
        });

        // EF Core
        services.AddDbContext<NotesDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("SqlDatabase")));

        // Azure service singletons — same implementations as the API, no ASP.NET dependencies
        services.AddSingleton<IBlobStorageService, BlobStorageService>();
        services.AddSingleton<IAIService, OpenAIService>();
        services.AddSingleton<IDocumentExtractionService, DocumentExtractionService>();

        // Repositories (scoped to match DbContext lifetime)
        services.AddScoped<INoteRepository, NoteRepository>();
        services.AddScoped<IAttachmentRepository, AttachmentRepository>();
    })
    .Build();

host.Run();
