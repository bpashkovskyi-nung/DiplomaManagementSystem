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
}
