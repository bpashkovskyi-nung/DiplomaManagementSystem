using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.ReadModels;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Student;

public enum StudentTimelineTone
{
    Neutral = 0,
    Success = 1,
    Danger = 2,
    Info = 3,
}

public sealed record StudentTimelineFileDto(string FileName, string ViewUrl);

public sealed record StudentTimelineEventDto(
    DateTimeOffset? OccurredAt,
    string Title,
    string? Detail,
    string? ActorName,
    string? Comment,
    IReadOnlyList<StudentTimelineFileDto> Files,
    StudentTimelineTone Tone,
    bool IsSecretaryOverride,
    bool PinToStart,
    bool PinToEnd,
    int TieBreak);

public static class StudentTimelineBuilder
{
    public static IReadOnlyList<StudentTimelineEventDto> Build(
        MyDiplomaAssignmentsDto? assignments,
        MyDiplomaHistoryDto? history,
        DiplomaDocumentsBundleDto? documents)
    {
        List<StudentTimelineEventDto> events = [];
        int tieBreak = 0;

        AddSupervisorEvent(events, assignments, ref tieBreak);

        IReadOnlyList<StudentTopicVersionDto> topics = history?.TopicVersions ?? [];
        IReadOnlyList<StudentAdmissionAttemptDto> attempts = history?.Attempts ?? [];
        IReadOnlyList<DiplomaCommentDto> comments = history?.Comments ?? [];
        List<DiplomaDocumentDto> files = EnumerateDocuments(documents).ToList();

        foreach (StudentTopicVersionDto version in topics
                     .OrderBy(version => version.SubmittedAt)
                     .ThenBy(version => version.VersionNumber))
        {
            AddTopicEvents(events, version, ref tieBreak);
        }

        Dictionary<Guid, List<DiplomaDocumentDto>> filesByAttempt = files
            .Where(file => file.AdmissionStepAttemptId is not null)
            .GroupBy(file => file.AdmissionStepAttemptId!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());

        foreach (StudentAdmissionAttemptDto attempt in attempts
                     .OrderBy(attempt => attempt.RecordedAt)
                     .ThenBy(attempt => attempt.AttemptNumber))
        {
            filesByAttempt.TryGetValue(attempt.Id, out List<DiplomaDocumentDto>? linkedFiles);
            Add(events, ref tieBreak, new StudentTimelineEventDto(
                attempt.RecordedAt,
                BuildAttemptTitle(attempt),
                null,
                attempt.RecordedByName,
                BlankToNull(attempt.Comment),
                MapFiles(linkedFiles),
                CheckpointOutcomeRules.IsPassing(attempt.Outcome)
                    ? StudentTimelineTone.Success
                    : StudentTimelineTone.Danger,
                attempt.IsSecretaryOverride,
                false,
                false,
                0));
        }

        foreach (DiplomaDocumentDto file in files.Where(file => file.AdmissionStepAttemptId is null)
                     .OrderBy(file => file.UploadedAt)
                     .ThenBy(file => file.VersionNumber))
        {
            Add(events, ref tieBreak, new StudentTimelineEventDto(
                file.UploadedAt,
                BuildFileTitle(file),
                null,
                null,
                null,
                [new StudentTimelineFileDto(file.FileName, file.ViewUrl)],
                StudentTimelineTone.Info,
                false,
                false,
                false,
                0));
        }

        foreach (DiplomaCommentDto comment in comments.OrderBy(comment => comment.CreatedAt))
        {
            if (IsCoveredByStructuredEvent(comment.Body, topics, attempts))
            {
                continue;
            }

            Add(events, ref tieBreak, new StudentTimelineEventDto(
                comment.CreatedAt,
                "Коментар",
                null,
                comment.AuthorName,
                comment.Body.Trim(),
                [],
                StudentTimelineTone.Neutral,
                false,
                false,
                false,
                0));
        }

        return Order(events);
    }

    public static IReadOnlyList<StudentTimelineEventDto> WithDefenceDate(
        IReadOnlyList<StudentTimelineEventDto> events,
        DateOnly? preferredDate,
        DateTimeOffset? requestedAt,
        DateOnly? confirmedDate)
    {
        List<StudentTimelineEventDto> items = events.ToList();
        int tieBreak = items.Count;
        if (preferredDate is { } preferred && requestedAt is { } requested)
        {
            items.Add(new StudentTimelineEventDto(
                requested,
                "Подано побажання дати захисту",
                preferred.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture),
                null,
                null,
                [],
                StudentTimelineTone.Info,
                false,
                false,
                false,
                tieBreak++));
        }

        if (confirmedDate is { } confirmed)
        {
            items.Add(new StudentTimelineEventDto(
                requestedAt?.AddSeconds(1),
                "Підтверджено дату захисту",
                confirmed.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture),
                null,
                null,
                [],
                StudentTimelineTone.Success,
                false,
                false,
                requestedAt is null,
                tieBreak));
        }

        return Order(items);
    }

    private static void AddSupervisorEvent(
        List<StudentTimelineEventDto> events,
        MyDiplomaAssignmentsDto? assignments,
        ref int tieBreak)
    {
        if (assignments?.SupervisorName is null || assignments.SupervisorAssignmentStatus is null)
        {
            return;
        }

        (string title, StudentTimelineTone tone) = assignments.SupervisorAssignmentStatus switch
        {
            SupervisorAssignmentStatus.Confirmed => ("Керівника підтверджено", StudentTimelineTone.Success),
            SupervisorAssignmentStatus.Pending => ("Запит керівнику очікує підтвердження", StudentTimelineTone.Info),
            SupervisorAssignmentStatus.Rejected => ("Керівник відхилив запит", StudentTimelineTone.Danger),
            _ => (string.Empty, StudentTimelineTone.Neutral),
        };

        if (title.Length == 0)
        {
            return;
        }

        Add(events, ref tieBreak, new StudentTimelineEventDto(
            null,
            title,
            assignments.SupervisorName,
            null,
            null,
            [],
            tone,
            false,
            true,
            false,
            0));
    }

    private static void AddTopicEvents(
        List<StudentTimelineEventDto> events,
        StudentTopicVersionDto version,
        ref int tieBreak)
    {
        Add(events, ref tieBreak, new StudentTimelineEventDto(
            version.SubmittedAt,
            $"Подано тему v{version.VersionNumber}",
            version.Title,
            null,
            null,
            [],
            StudentTimelineTone.Info,
            false,
            false,
            false,
            0));

        bool supervisorRejected = version.Status == TopicVersionStatus.Rejected
                                  && version.ReviewedAt is null
                                  && version.SupervisorReviewedAt is not null;
        if (version.SupervisorReviewedAt is { } supervisorReviewedAt)
        {
            Add(events, ref tieBreak, new StudentTimelineEventDto(
                supervisorReviewedAt,
                supervisorRejected ? "Керівник відхилив тему" : "Керівник погодив тему",
                version.Title,
                version.SupervisorReviewedByName,
                supervisorRejected ? BlankToNull(version.RejectionReason) : null,
                [],
                supervisorRejected ? StudentTimelineTone.Danger : StudentTimelineTone.Success,
                false,
                false,
                false,
                0));
        }

        if (version.ReviewedAt is { } reviewedAt)
        {
            bool approved = version.Status == TopicVersionStatus.Approved;
            Add(events, ref tieBreak, new StudentTimelineEventDto(
                reviewedAt,
                approved ? "Завідувач затвердив тему" : "Завідувач відхилив тему",
                version.Title,
                version.ReviewedByName,
                approved ? null : BlankToNull(version.RejectionReason),
                [],
                approved ? StudentTimelineTone.Success : StudentTimelineTone.Danger,
                false,
                false,
                false,
                0));
        }
    }

    private static string BuildAttemptTitle(StudentAdmissionAttemptDto attempt)
    {
        string title =
            $"{WorkflowUkrainianLabels.FormatAdmissionStep(attempt.Step)} · спроба {attempt.AttemptNumber} · {WorkflowUkrainianLabels.FormatCheckpointOutcome(attempt.Outcome)}";
        return attempt.IsSecretaryOverride
            ? $"{title} · {WorkflowUkrainianLabels.SecretaryOverrideBadge}"
            : title;
    }

    private static string BuildFileTitle(DiplomaDocumentDto file) => file.Kind switch
    {
        DiplomaDocumentKind.StudentWork => $"Завантажено роботу v{file.VersionNumber}",
        DiplomaDocumentKind.SupervisorFeedback => "Додано відгук керівника",
        DiplomaDocumentKind.AntiPlagiarismReport => "Додано звіт антиплагіату",
        DiplomaDocumentKind.ExternalReview => "Додано рецензію",
        _ => file.FileName,
    };

    private static bool IsCoveredByStructuredEvent(
        string body,
        IReadOnlyList<StudentTopicVersionDto> topics,
        IReadOnlyList<StudentAdmissionAttemptDto> attempts)
    {
        string trimmed = body.Trim();
        if (trimmed.Length == 0)
        {
            return true;
        }

        foreach (StudentTopicVersionDto version in topics)
        {
            if (ContainsText(trimmed, version.RejectionReason))
            {
                return true;
            }
        }

        foreach (StudentAdmissionAttemptDto attempt in attempts)
        {
            if (ContainsText(trimmed, attempt.Comment))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsText(string body, string? covered)
    {
        string? trimmed = BlankToNull(covered);
        return trimmed is not null && body.Contains(trimmed, StringComparison.Ordinal);
    }

    private static IReadOnlyList<StudentTimelineFileDto> MapFiles(IReadOnlyList<DiplomaDocumentDto>? files) =>
        files is null
            ? []
            : files
                .OrderBy(file => file.UploadedAt)
                .Select(file => new StudentTimelineFileDto(file.FileName, file.ViewUrl))
                .ToList();

    private static IEnumerable<DiplomaDocumentDto> EnumerateDocuments(DiplomaDocumentsBundleDto? documents)
    {
        if (documents is null)
        {
            yield break;
        }

        if (documents.AllDocuments is not null)
        {
            foreach (DiplomaDocumentDto file in documents.AllDocuments)
            {
                yield return file;
            }

            yield break;
        }

        foreach (DiplomaDocumentDto file in documents.StudentWorkVersions)
        {
            yield return file;
        }

        if (documents.LatestSupervisorFeedback is not null)
        {
            yield return documents.LatestSupervisorFeedback;
        }

        if (documents.LatestAntiPlagiarismReport is not null)
        {
            yield return documents.LatestAntiPlagiarismReport;
        }

        if (documents.LatestExternalReview is not null)
        {
            yield return documents.LatestExternalReview;
        }
    }

    private static void Add(
        List<StudentTimelineEventDto> events,
        ref int tieBreak,
        StudentTimelineEventDto source)
    {
        events.Add(source with { TieBreak = tieBreak });
        tieBreak++;
    }

    private static IReadOnlyList<StudentTimelineEventDto> Order(List<StudentTimelineEventDto> events) =>
        events
            .OrderBy(item => item.PinToStart ? 0 : item.PinToEnd ? 2 : 1)
            .ThenBy(item => item.OccurredAt ?? DateTimeOffset.MinValue)
            .ThenBy(item => item.TieBreak)
            .ToList();

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
