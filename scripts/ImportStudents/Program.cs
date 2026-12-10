using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Import.Contracts;
using DiplomaManagementSystem.Application.Import.Models;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

string repoRoot = FindRepoRoot();
string csvPath = args.ElementAtOrDefault(0)
    ?? Path.Combine(repoRoot, "scripts", "data", "students-ki232.csv");
string? connectionOverride = args.ElementAtOrDefault(1)
    ?? Environment.GetEnvironmentVariable("DIPLOMA_REPAIR_PG");

if (!File.Exists(csvPath))
{
    throw new FileNotFoundException($"CSV not found: {csvPath}");
}

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Configuration
    .AddJsonFile(Path.Combine(repoRoot, "src", "DiplomaManagementSystem.Web", "appsettings.json"), optional: false)
    .AddJsonFile(
        Path.Combine(repoRoot, "src", "DiplomaManagementSystem.Web", "appsettings.Development.local.json"),
        optional: true);

if (!string.IsNullOrWhiteSpace(connectionOverride))
{
    builder.Configuration.AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connectionOverride,
        });
}

builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

using IHost host = builder.Build();
await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
IServiceProvider services = scope.ServiceProvider;

IApplicationDbContext dbContext = services.GetRequiredService<IApplicationDbContext>();
var bachelorSession = await dbContext.DefenceSessions
    .AsNoTracking()
    .Where(session => session.Status == DefenceSessionStatus.Active
                      && session.Type == DefenceSessionType.Bachelor)
    .OrderByDescending(session => session.CreatedAt)
    .Select(session => new { session.Id, session.Year, session.Semester })
    .FirstOrDefaultAsync();

if (bachelorSession is null)
{
    throw new InvalidOperationException("No active bachelor defence session found.");
}

Console.WriteLine($"Session: {bachelorSession.Id} (Bachelor {bachelorSession.Year}, sem {bachelorSession.Semester})");
Console.WriteLine($"CSV: {csvPath}");

await using FileStream stream = File.OpenRead(csvPath);
IStudentImportService importService = services.GetRequiredService<IStudentImportService>();
ImportResult result = await importService.ImportAsync(bachelorSession.Id, stream, Path.GetFileName(csvPath));

Console.WriteLine($"Total={result.TotalRows} Imported={result.ImportedCount} Skipped={result.SkippedCount}");
foreach (string error in result.Errors)
{
    Console.WriteLine($"  ! {error}");
}

static string FindRepoRoot()
{
    DirectoryInfo? current = new(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "DiplomaManagementSystem.slnx"))
            || File.Exists(Path.Combine(current.FullName, "DiplomaManagementSystem.sln")))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    return Directory.GetCurrentDirectory();
}
