using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

string repoRoot = FindRepoRoot();
string? connectionOverride = args.ElementAtOrDefault(0)
    ?? Environment.GetEnvironmentVariable("DIPLOMA_REPAIR_PG");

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
IApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

DefenceSession session = await dbContext.DefenceSessions
    .AsNoTracking()
    .Where(item => item.Status == DefenceSessionStatus.Active && item.Type == DefenceSessionType.Bachelor)
    .OrderByDescending(item => item.CreatedAt)
    .FirstOrDefaultAsync()
    ?? throw new InvalidOperationException("No active bachelor defence session found.");

Console.WriteLine($"Session: {session.Id} (Bachelor {session.Year}, sem {session.Semester})");

Dictionary<string, Guid> groupsByName = await dbContext.StudyGroups
    .AsNoTracking()
    .Where(group => group.DefenceSessionId == session.Id)
    .ToDictionaryAsync(group => group.Name, group => group.Id, StringComparer.OrdinalIgnoreCase);

Console.WriteLine($"Groups: {string.Join(", ", groupsByName.Keys.OrderBy(name => name))}");

List<ApplicationUser> employees = await dbContext.Users
    .AsNoTracking()
    .Where(user => user.UserKind == UserKind.Employee)
    .ToListAsync();

Console.WriteLine($"Employees: {employees.Count}");

// Spreadsheet ДПР for керівництво is hours (8h = 1 student). Рецензент ДПР = student count.
List<LimitSpec> specs =
[
    // КІ-23-1 керівництво
    new("КІ-23-1", "Бабчук", 3, null),
    new("КІ-23-1", "Бузоверя", 1, null),
    new("КІ-23-1", "Возний І", 2, null),
    new("КІ-23-1", "Гарасимів В", 1, null),
    new("КІ-23-1", "Гарасимів Т", 1, null),
    new("КІ-23-1", "Гринчишин", 1, null),
    new("КІ-23-1", "Гуменюк", 1, null),
    new("КІ-23-1", "Заячук", 2, null),
    new("КІ-23-1", "Кропивницька", 1, null),
    new("КІ-23-1", "Кропивницький", 2, null),
    new("КІ-23-1", "Лазорів", 1, null),
    new("КІ-23-1", "Мануляк", 1, null),
    new("КІ-23-1", "Мойсеєнко", 2, null),
    new("КІ-23-1", "Пашковський", 1, null),
    new("КІ-23-1", "Яковин", 1, null),

    // КІ-23-1 рецензенти
    new("КІ-23-1", "Бабчук", null, 2),
    new("КІ-23-1", "Бузоверя", null, 1),
    new("КІ-23-1", "Возний І", null, 2),
    new("КІ-23-1", "Гарасимів Т", null, 2),
    new("КІ-23-1", "Гарасимів В", null, 1),
    new("КІ-23-1", "Гринчишин", null, 3),
    new("КІ-23-1", "Заячук", null, 2),
    new("КІ-23-1", "Кропивницька", null, 2),
    new("КІ-23-1", "Лазорів", null, 1),
    new("КІ-23-1", "Мануляк", null, 2),
    new("КІ-23-1", "Мойсеєнко", null, 1),
    new("КІ-23-1", "Пашковський", null, 1),
    new("КІ-23-1", "Яковин", null, 1),

    // КІ-23-2 керівництво
    new("КІ-23-2", "Бабчук", 2, null),
    new("КІ-23-2", "Бузоверя", 1, null),
    new("КІ-23-2", "Возний І", 1, null),
    new("КІ-23-2", "Гарасимів В", 1, null),
    new("КІ-23-2", "Гарасимів Т", 2, null),
    new("КІ-23-2", "Гринчишин", 2, null),
    new("КІ-23-2", "Гуменюк", 1, null),
    new("КІ-23-2", "Заячук", 2, null),
    new("КІ-23-2", "Кропивницька", 1, null),
    new("КІ-23-2", "Кропивницький", 2, null),
    new("КІ-23-2", "Лазорів", 1, null),
    new("КІ-23-2", "Мельничук С", 2, null),
    new("КІ-23-2", "Мойсеєнко", 2, null),
    new("КІ-23-2", "Топалов", 1, null),
    new("КІ-23-2", "Яковин", 1, null),

    // КІ-23-2 рецензенти
    new("КІ-23-2", "Бабчук", null, 2),
    new("КІ-23-2", "Бузоверя", null, 1),
    new("КІ-23-2", "Возний І", null, 1),
    new("КІ-23-2", "Гарасимів Т", null, 2),
    new("КІ-23-2", "Гарасимів В", null, 1),
    new("КІ-23-2", "Гринчишин", null, 3),
    new("КІ-23-2", "Заячук", null, 2),
    new("КІ-23-2", "Кропивницька", null, 2),
    new("КІ-23-2", "Кропивницький", null, 1),
    new("КІ-23-2", "Лазорів", null, 1),
    new("КІ-23-2", "Мануляк", null, 2),
    new("КІ-23-2", "Мойсеєнко", null, 2),
    new("КІ-23-2", "Пашковський", null, 1),
    new("КІ-23-2", "Яковин", null, 1),
];

Dictionary<(string Group, string Key), (int? Supervisor, int? Reviewer)> merged = new();
foreach (LimitSpec spec in specs)
{
    (string Group, string Key) key = (NormalizeGroup(spec.GroupName), spec.EmployeeKey);
    merged.TryGetValue(key, out (int? Supervisor, int? Reviewer) existing);
    merged[key] = (
        spec.MaxSupervisor ?? existing.Supervisor,
        spec.MaxReviewer ?? existing.Reviewer);
}

int upserted = 0;
List<string> missingEmployees = [];
List<string> missingGroups = [];

foreach (((string GroupName, string EmployeeKey), (int? MaxSupervisor, int? MaxReviewer)) in merged)
{
    string resolvedGroupName = ResolveGroupName(GroupName, groupsByName);
    if (resolvedGroupName is null || !groupsByName.TryGetValue(resolvedGroupName, out Guid groupId))
    {
        missingGroups.Add(GroupName);
        continue;
    }

    ApplicationUser? employee = ResolveEmployee(EmployeeKey, employees);
    if (employee is null)
    {
        missingEmployees.Add($"{GroupName}/{EmployeeKey}");
        continue;
    }

    EmployeeGroupWorkloadLimit? existing = await dbContext.EmployeeGroupWorkloadLimits
        .FirstOrDefaultAsync(limit => limit.StudyGroupId == groupId && limit.EmployeeId == employee.Id);

    if (existing is null)
    {
        dbContext.EmployeeGroupWorkloadLimits.Add(new EmployeeGroupWorkloadLimit
        {
            Id = Guid.NewGuid(),
            StudyGroupId = groupId,
            EmployeeId = employee.Id,
            MaxSupervisorStudents = MaxSupervisor,
            MaxReviewerStudents = MaxReviewer,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
    }
    else
    {
        existing.MaxSupervisorStudents = MaxSupervisor;
        existing.MaxReviewerStudents = MaxReviewer;
        existing.UpdatedAt = DateTimeOffset.UtcNow;
    }

    upserted++;
    Console.WriteLine(
        $"  {resolvedGroupName} | {employee.FullName}: supervisor={MaxSupervisor?.ToString() ?? "-"}, reviewer={MaxReviewer?.ToString() ?? "-"}");
}

await dbContext.SaveChangesAsync();

Console.WriteLine($"Upserted={upserted}");
if (missingGroups.Count > 0)
{
    Console.WriteLine("Missing groups:");
    foreach (string name in missingGroups.Distinct())
    {
        Console.WriteLine($"  ! {name}");
    }
}

if (missingEmployees.Count > 0)
{
    Console.WriteLine("Missing employees:");
    foreach (string item in missingEmployees.Distinct())
    {
        Console.WriteLine($"  ! {item}");
    }
}

static string NormalizeGroup(string name) => name.Trim();

static string? ResolveGroupName(string wanted, Dictionary<string, Guid> groupsByName)
{
    if (groupsByName.ContainsKey(wanted))
    {
        return groupsByName.Keys.First(key => key.Equals(wanted, StringComparison.OrdinalIgnoreCase));
    }

    // Spreadsheet КІ-23-1 vs imported КІ-231
    string compact = wanted.Replace("-", string.Empty, StringComparison.Ordinal);
    foreach (string existing in groupsByName.Keys)
    {
        if (existing.Replace("-", string.Empty, StringComparison.Ordinal)
            .Equals(compact, StringComparison.OrdinalIgnoreCase))
        {
            return existing;
        }
    }

    return null;
}

static ApplicationUser? ResolveEmployee(string key, List<ApplicationUser> employees)
{
    string[] parts = key.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    string surname = parts[0];
    string? initial = parts.Length > 1 ? parts[1] : null;

    List<ApplicationUser> bySurname = employees
        .Where(user => user.FullName.StartsWith(surname, StringComparison.OrdinalIgnoreCase)
                       || user.FullName.Contains($" {surname} ", StringComparison.OrdinalIgnoreCase)
                       || user.FullName.EndsWith($" {surname}", StringComparison.OrdinalIgnoreCase))
        .Where(user =>
        {
            string[] nameParts = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return nameParts.Any(part => part.Equals(surname, StringComparison.OrdinalIgnoreCase));
        })
        .ToList();

    // Prefer exact first-token surname match (Ukrainian "Прізвище Ім'я По батькові")
    bySurname = employees
        .Where(user =>
        {
            string[] nameParts = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return nameParts.Length > 0 && nameParts[0].Equals(surname, StringComparison.OrdinalIgnoreCase);
        })
        .ToList();

    if (bySurname.Count == 0)
    {
        // Soft match for OCR variants / apostrophes
        bySurname = employees
            .Where(user =>
            {
                string[] nameParts = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return nameParts.Length > 0
                       && NormalizePersonToken(nameParts[0]).Equals(
                           NormalizePersonToken(surname),
                           StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    if (initial is not null)
    {
        bySurname = bySurname
            .Where(user =>
            {
                string[] nameParts = user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return nameParts.Length > 1
                       && nameParts[1].StartsWith(initial, StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    return bySurname.Count == 1 ? bySurname[0] : null;
}

static string NormalizePersonToken(string value) =>
    value.Replace("*", string.Empty, StringComparison.Ordinal)
        .Replace("'", string.Empty, StringComparison.Ordinal)
        .Replace("’", string.Empty, StringComparison.Ordinal)
        .Replace("ʼ", string.Empty, StringComparison.Ordinal);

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

internal sealed record LimitSpec(string GroupName, string EmployeeKey, int? MaxSupervisor, int? MaxReviewer);
