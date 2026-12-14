using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.ReadModels;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentTimelineBuilderTests
{
    [Fact]
    public void Build_MergesTopicChecksFilesAndSkipsDuplicateComments()
    {
        Guid attemptId = Guid.NewGuid();
        DateTimeOffset submitted = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset supervisorAt = submitted.AddHours(2);
        DateTimeOffset headAt = submitted.AddDays(1);
        DateTimeOffset uploaded = headAt.AddHours(3);

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.Build(
            new MyDiplomaAssignmentsDto(
                "Петро",
                Guid.NewGuid(),
                SupervisorAssignmentStatus.Confirmed,
                "Тема",
                TopicVersionStatus.Rejected),
            new MyDiplomaHistoryDto(
                [],
                [
                    new StudentTopicVersionDto(
                        Guid.NewGuid(),
                        1,
                        "Тема",
                        TopicVersionStatus.Rejected,
                        "Занадто широко",
                        submitted,
                        headAt,
                        "Завідувач",
                        supervisorAt,
                        "Петро"),
                ],
                [
                    new DiplomaCommentDto("Завідувач", "Занадто широко", headAt),
                    new DiplomaCommentDto("Петро", "Автоматично відхилено: ліміт місць вичерпано.", submitted.AddHours(-1)),
                ],
                [
                    new StudentAdmissionAttemptDto(
                        attemptId,
                        AdmissionStep.FormattingReview,
                        1,
                        CheckpointOutcome.NotApproved,
                        "Поля",
                        "Нормоконтролер",
                        uploaded,
                        false),
                ]),
            new DiplomaDocumentsBundleDto(
                [],
                null,
                null,
                null,
                [
                    new DiplomaDocumentDto(
                        Guid.NewGuid(),
                        DiplomaDocumentKind.StudentWork,
                        2,
                        "work.pdf",
                        "/w",
                        10,
                        uploaded,
                        null),
                    new DiplomaDocumentDto(
                        Guid.NewGuid(),
                        DiplomaDocumentKind.SupervisorFeedback,
                        1,
                        "feedback.pdf",
                        "/f",
                        10,
                        uploaded,
                        attemptId),
                ]));

        Assert.Equal("Керівника підтверджено", events[0].Title);
        Assert.Contains(events, item => item.Title == "Подано тему v1" && item.Detail == "Тема");
        Assert.Contains(events, item => item.Title == "Керівник погодив тему");
        Assert.Contains(events, item => item.Title == "Завідувач відхилив тему" && item.Comment == "Занадто широко");
        Assert.DoesNotContain(events, item => item.Title == "Коментар" && item.Comment == "Занадто широко");
        Assert.Contains(events, item => item.Title == "Коментар" && item.Comment!.Contains("Автоматично", StringComparison.Ordinal));

        StudentTimelineEventDto attempt = Assert.Single(events, item => item.Title.Contains("Нормоконтроль", StringComparison.Ordinal));
        Assert.Equal("feedback.pdf", Assert.Single(attempt.Files).FileName);
        Assert.Contains(events, item => item.Title == "Завантажено роботу v2");

        List<DateTimeOffset> times = events
            .Where(item => item.OccurredAt is not null)
            .Select(item => item.OccurredAt!.Value)
            .ToList();
        Assert.Equal(times.OrderBy(time => time).ToList(), times);
    }

    [Fact]
    public void WithDefenceDate_WhenPreferenceAndConfirmationExist_AddsOrderedEvents()
    {
        DateTimeOffset requestedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.WithDefenceDate(
            [],
            new DateOnly(2027, 1, 15),
            requestedAt,
            new DateOnly(2027, 1, 20));

        Assert.Collection(events,
            requested =>
            {
                Assert.Equal("Подано побажання дати захисту", requested.Title);
                Assert.Equal("15.01.2027", requested.Detail);
                Assert.Equal(StudentTimelineTone.Info, requested.Tone);
            },
            confirmed =>
            {
                Assert.Equal("Підтверджено дату захисту", confirmed.Title);
                Assert.Equal("20.01.2027", confirmed.Detail);
                Assert.Equal(requestedAt.AddSeconds(1), confirmed.OccurredAt);
                Assert.Equal(StudentTimelineTone.Success, confirmed.Tone);
            });
    }

    [Fact]
    public void Build_WhenSupervisorRejectedAndCommentsAreCovered_EmitsOnlyStructuredEvents()
    {
        DateTimeOffset occurredAt = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        Guid attemptId = Guid.NewGuid();
        StudentTopicVersionDto topic = new(
            Guid.NewGuid(),
            1,
            "Тема",
            TopicVersionStatus.Rejected,
            " Потрібні зміни ",
            occurredAt,
            null,
            null,
            occurredAt.AddHours(1),
            "Керівник");

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.Build(
            new MyDiplomaAssignmentsDto("Керівник", Guid.NewGuid(), (SupervisorAssignmentStatus)999, null, null),
            new MyDiplomaHistoryDto(
                [],
                [topic],
                [
                    new DiplomaCommentDto("Керівник", "   ", occurredAt),
                    new DiplomaCommentDto("Керівник", "Потрібні зміни", occurredAt.AddMinutes(1)),
                    new DiplomaCommentDto("Рецензент", "Причина перевірки", occurredAt.AddMinutes(2)),
                ],
                [new StudentAdmissionAttemptDto(
                    attemptId,
                    AdmissionStep.FormattingReview,
                    1,
                    CheckpointOutcome.NotApproved,
                    " Причина перевірки ",
                    "Рецензент",
                    occurredAt.AddHours(2),
                    true)]),
            new DiplomaDocumentsBundleDto(
                [],
                null,
                null,
                null,
                [new DiplomaDocumentDto(
                    Guid.NewGuid(),
                    (DiplomaDocumentKind)999,
                    1,
                    "legacy-file.bin",
                    "/legacy",
                    10,
                    occurredAt.AddHours(3),
                    null)]));

        StudentTimelineEventDto supervisorRejection = Assert.Single(events, item => item.Title == "Керівник відхилив тему");
        Assert.Equal("Потрібні зміни", supervisorRejection.Comment);
        Assert.Equal(StudentTimelineTone.Danger, supervisorRejection.Tone);
        StudentTimelineEventDto attempt = Assert.Single(events, item => item.Title.Contains("спроба 1", StringComparison.Ordinal));
        Assert.True(attempt.IsSecretaryOverride);
        Assert.Equal("Причина перевірки", attempt.Comment);
        Assert.Empty(attempt.Files);
        Assert.Contains(events, item => item.Title == "legacy-file.bin");
        Assert.DoesNotContain(events, item => item.Title == "Коментар");
        Assert.DoesNotContain(events, item => item.Title is
            "Керівника підтверджено"
            or "Запит керівнику очікує підтвердження"
            or "Керівник відхилив запит");
    }

    [Fact]
    public void WithDefenceDate_WhenOnlyConfirmedDateExists_PinsConfirmationToEnd()
    {
        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.WithDefenceDate(
            [],
            preferredDate: null,
            requestedAt: null,
            new DateOnly(2027, 2, 3));

        StudentTimelineEventDto confirmed = Assert.Single(events);
        Assert.Equal("03.02.2027", confirmed.Detail);
        Assert.Null(confirmed.OccurredAt);
        Assert.True(confirmed.PinToEnd);
    }
}
