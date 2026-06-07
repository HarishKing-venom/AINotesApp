using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AzureNotesAPI.Infrastructure.Data;

/// <summary>
/// Design-time factory used exclusively by EF Core CLI tools (migrations).
/// Uses a local SQL Server connection string so tools work without Key Vault.
/// </summary>
public class NotesDbContextFactory : IDesignTimeDbContextFactory<NotesDbContext>
{
    public NotesDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NotesDbContext>();

        // Design-time only — never used at runtime.
        // Override with AZURE_NOTES_CONNSTR env var if needed locally.
        var connectionString = Environment.GetEnvironmentVariable("AZURE_NOTES_CONNSTR")
            ?? "Server=(localdb)\\mssqllocaldb;Database=AzureNotesDB;Trusted_Connection=True;";

        optionsBuilder.UseSqlServer(connectionString);
        return new NotesDbContext(optionsBuilder.Options);
    }
}
