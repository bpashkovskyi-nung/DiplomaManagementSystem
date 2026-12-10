using System.Text.Json;

using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

const string repositoryPath = @"D:\Development\Nung\diploma-management-system";
bool apply = args.Any(argument => argument.Equals("--apply", StringComparison.OrdinalIgnoreCase));
string? outputArgument = args.FirstOrDefault(argument =>
    !argument.Equals("--apply", StringComparison.OrdinalIgnoreCase));
string outputPath = outputArgument is not null
    ? Path.GetFullPath(outputArgument)
    : Path.Combine(
        repositoryPath,
        "docs",
        "reviews",
        $"audit-candidates-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");

IConfiguration configuration = new ConfigurationBuilder()
    .SetBasePath(Path.Combine(repositoryPath, "src", "DiplomaManagementSystem.Web"))
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

ServiceCollection services = new();
services.AddSingleton<IConfiguration>(configuration);
services.AddApplication();
services.AddInfrastructure(configuration);

await using ServiceProvider provider = services.BuildServiceProvider();
await using AsyncServiceScope scope = provider.CreateAsyncScope();
ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

if (args.Any(argument =>
        argument.Equals("--cleanup-duplicate-audit-candidates", StringComparison.OrdinalIgnoreCase)))
{
    List<AuditLog> duplicateRows = await dbContext.AuditLogs
        .Where(log => log.SourceKey != null
                      && log.SourceKey.StartsWith("audit:")
                      && log.Provenance != "Live")
        .ToListAsync();

    await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction cleanupTransaction =
        await dbContext.Database.BeginTransactionAsync();
    dbContext.AuditLogs.RemoveRange(duplicateRows);
    await dbContext.SaveChangesAsync();
    await cleanupTransaction.CommitAsync();

    Console.WriteLine($"Removed duplicate historical audit rows: {duplicateRows.Count}");
    return;
}

Dictionary<Guid, DiplomaSnapshot> diplomas = await dbContext.Diplomas
    .AsNoTracking()
    .Select(diploma => new DiplomaSnapshot(
        diploma.Id,
        diploma.StudentId,
        diploma.DefenceSessionId))
    .ToDictionaryAsync(item => item.Id);

List<AuditCandidate> candidates = [];

List<AuditLog> existingAudit = await dbContext.AuditLogs
    .AsNoTracking()
    .ToListAsync();
foreach (AuditLog audit in existingAudit)
{
    string confidence = audit.Confidence == "Derived"
        ? "HistoricalDerived"
        : "HistoricalExact";

    candidates.Add(new AuditCandidate(
        audit.SourceKey ?? $"audit:{audit.Id}",
        "audit_logs",
        audit.Id,
        audit.EntityType,
        audit.EntityId,
        audit.Action,
        audit.PerformedById,
        audit.PerformedAt,
        audit.OldValue,
        audit.NewValue,
        audit.DefenceSessionId,
        confidence,
        "Existing audit row."));
}

List<DiplomaAdmissionStepAttempt> attempts = await dbContext.DiplomaAdmissionStepAttempts
    .AsNoTracking()
    .ToListAsync();
foreach (DiplomaAdmissionStepAttempt attempt in attempts)
{
    if (!diplomas.TryGetValue(attempt.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"attempt:{attempt.Id}",
        nameof(DiplomaAdmissionStepAttempt),
        attempt.Id,
        nameof(DiplomaAdmissionStepAttempt),
        attempt.Id,
        "CompleteAdmissionStep",
        attempt.RecordedById,
        attempt.RecordedAt,
        null,
        $"DiplomaId={attempt.DiplomaId};Step={attempt.Step};Outcome={attempt.Outcome};Comment={attempt.Comment}",
        diploma.DefenceSessionId,
        "HistoricalExact",
        "Admission attempt stores actor, timestamp, step and outcome."));
}

List<DiplomaDocument> documents = await dbContext.DiplomaDocuments
    .AsNoTracking()
    .ToListAsync();
foreach (DiplomaDocument document in documents)
{
    if (!diplomas.TryGetValue(document.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"document:{document.Id}",
        nameof(DiplomaDocument),
        document.Id,
        nameof(DiplomaDocument),
        document.Id,
        "UploadDocument",
        document.UploadedById,
        document.UploadedAt,
        null,
        $"DiplomaId={document.DiplomaId};Kind={document.Kind};FileName={document.FileName};Version={document.VersionNumber}",
        diploma.DefenceSessionId,
        "HistoricalExact",
        "Document stores uploader and upload timestamp."));
}

List<DiplomaComment> comments = await dbContext.DiplomaComments
    .AsNoTracking()
    .ToListAsync();
foreach (DiplomaComment comment in comments)
{
    if (!diplomas.TryGetValue(comment.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"comment:{comment.Id}",
        nameof(DiplomaComment),
        comment.Id,
        nameof(DiplomaComment),
        comment.Id,
        "AddComment",
        comment.AuthorId,
        comment.CreatedAt,
        null,
        $"DiplomaId={comment.DiplomaId};Body={comment.Body}",
        diploma.DefenceSessionId,
        "HistoricalExact",
        "Comment stores author and creation timestamp."));
}

List<DefenceDatePreference> datePreferences = await dbContext.DefenceDatePreferences
    .AsNoTracking()
    .ToListAsync();
foreach (DefenceDatePreference preference in datePreferences)
{
    if (!diplomas.TryGetValue(preference.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"date-preference:{preference.Id}",
        nameof(DefenceDatePreference),
        preference.Id,
        nameof(DefenceDatePreference),
        preference.Id,
        "RequestDefenceDate",
        preference.RequesterUserId,
        preference.RequestedAt,
        null,
        $"DiplomaId={preference.DiplomaId};OptionId={preference.DefenceDateOptionId};RequesterType={preference.RequesterType}",
        diploma.DefenceSessionId,
        "HistoricalExact",
        "Date preference stores requester and request timestamp."));
}

List<DiplomaTopicVersion> topics = await dbContext.DiplomaTopicVersions
    .AsNoTracking()
    .ToListAsync();
foreach (DiplomaTopicVersion topic in topics)
{
    if (!diplomas.TryGetValue(topic.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"topic-submission:{topic.Id}",
        nameof(DiplomaTopicVersion),
        topic.Id,
        nameof(DiplomaTopicVersion),
        topic.Id,
        "SubmitTopic",
        diploma.StudentId,
        topic.SubmittedAt,
        null,
        $"DiplomaId={topic.DiplomaId};Title={topic.Title};Version={topic.VersionNumber}",
        diploma.DefenceSessionId,
        "HistoricalDerived",
        "Submission actor is inferred from Diploma.StudentId; the topic stores SubmittedAt."));

    if (topic.SupervisorReviewedById is Guid supervisorReviewer
        && topic.SupervisorReviewedAt is DateTimeOffset supervisorReviewedAt)
    {
        candidates.Add(new AuditCandidate(
            $"topic-supervisor-review:{topic.Id}",
            nameof(DiplomaTopicVersion),
            topic.Id,
            nameof(DiplomaTopicVersion),
            topic.Id,
            topic.Status == TopicVersionStatus.Rejected
                ? "RejectTopicAsSupervisor"
                : "ApproveTopicAsSupervisor",
            supervisorReviewer,
            supervisorReviewedAt,
            "TopicVersionStatus=PendingSupervisor",
            $"TopicVersionStatus={topic.Status};Reason={topic.RejectionReason}",
            diploma.DefenceSessionId,
            "HistoricalDerived",
            "Supervisor review fields store actor/time; migration history may have inferred some values."));
    }

    if (topic.ReviewedById is Guid reviewer
        && topic.ReviewedAt is DateTimeOffset reviewedAt)
    {
        candidates.Add(new AuditCandidate(
            $"topic-review:{topic.Id}",
            nameof(DiplomaTopicVersion),
            topic.Id,
            nameof(DiplomaTopicVersion),
            topic.Id,
            "ReviewTopic",
            reviewer,
            reviewedAt,
            null,
            $"TopicVersionStatus={topic.Status};Reason={topic.RejectionReason}",
            diploma.DefenceSessionId,
            "HistoricalDerived",
            "Generic review fields do not always distinguish supervisor from department head."));
    }
}

List<DiplomaMilestoneProgress> milestones = await dbContext.DiplomaMilestoneProgressEntries
    .AsNoTracking()
    .ToListAsync();
foreach (DiplomaMilestoneProgress progress in milestones)
{
    if (!diplomas.TryGetValue(progress.DiplomaId, out DiplomaSnapshot? diploma))
    {
        continue;
    }

    candidates.Add(new AuditCandidate(
        $"milestone:{progress.Id}",
        nameof(DiplomaMilestoneProgress),
        progress.Id,
        nameof(DiplomaMilestoneProgress),
        progress.Id,
        "RecordMilestoneProgress",
        progress.RecordedByUserId,
        progress.RecordedAt,
        null,
        $"DiplomaId={progress.DiplomaId};MilestoneId={progress.MilestoneId};ActualPercent={progress.ActualPercent}",
        diploma.DefenceSessionId,
        "HistoricalExact",
        "Milestone row stores actor and timestamp."));
}

Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
};
await File.WriteAllTextAsync(outputPath, JsonSerializer.Serialize(candidates, jsonOptions));

Console.WriteLine($"Candidates: {candidates.Count}");
Console.WriteLine($"Output: {outputPath}");
Console.WriteLine($"Exact: {candidates.Count(candidate => candidate.Confidence == "HistoricalExact")}");
Console.WriteLine($"Derived: {candidates.Count(candidate => candidate.Confidence == "HistoricalDerived")}");

if (apply)
{
    Dictionary<Guid, string> actorNames = await dbContext.Users
        .AsNoTracking()
        .Where(user => user.Email != null)
        .ToDictionaryAsync(user => user.Id, user => user.FullName);

    HashSet<string> existingSourceKeys = (await dbContext.AuditLogs
            .AsNoTracking()
            .Where(log => log.SourceKey != null)
            .Select(log => log.SourceKey!)
            .ToListAsync())
        .ToHashSet(StringComparer.Ordinal);

    await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
        await dbContext.Database.BeginTransactionAsync();

    int inserted = 0;
    foreach (AuditCandidate candidate in candidates)
    {
        if (!existingSourceKeys.Add(candidate.SourceKey)
            || candidate.PerformedAt is not DateTimeOffset performedAt)
        {
            continue;
        }

        dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = candidate.EntityType,
            EntityId = candidate.EntityId,
            Action = candidate.Action,
            OldValue = candidate.OldValue,
            NewValue = candidate.NewValue,
            PerformedById = candidate.PerformedById,
            ActorNameSnapshot = candidate.PerformedById is Guid actorId
                                 && actorNames.TryGetValue(actorId, out string? actorName)
                ? actorName
                : null,
            PerformedAt = performedAt,
            DefenceSessionId = candidate.DefenceSessionId,
            Provenance = candidate.Confidence,
            Confidence = candidate.Confidence == "HistoricalExact" ? "Exact" : "Derived",
            SourceKey = candidate.SourceKey,
        });
        inserted++;

        if (inserted % 100 == 0)
        {
            await dbContext.SaveChangesAsync();
        }
    }

    await dbContext.SaveChangesAsync();
    await transaction.CommitAsync();
    Console.WriteLine($"Inserted: {inserted}");
}

internal sealed record DiplomaSnapshot(Guid Id, Guid StudentId, Guid DefenceSessionId);

internal sealed record AuditCandidate(
    string SourceKey,
    string SourceTable,
    Guid SourceId,
    string EntityType,
    Guid EntityId,
    string Action,
    Guid? PerformedById,
    DateTimeOffset? PerformedAt,
    string? OldValue,
    string? NewValue,
    Guid? DefenceSessionId,
    string Confidence,
    string Reason);
