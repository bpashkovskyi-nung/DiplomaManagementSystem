using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentTimelineOrderingTests
{
    [Fact]
    public void Build_MultipleAttemptsAndFiles_LinksOnlyMatchingFilesInUploadOrder()
    {
        DateTimeOffset time = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        StudentAdmissionAttemptDto[] attempts =
        [
            new(second, AdmissionStep.ExternalReview, 2, CheckpointOutcome.Approved, null, "Reviewer", time.AddHours(2), false),
            new(first, AdmissionStep.ExternalReview, 1, CheckpointOutcome.NotApproved, "Revise", "Reviewer", time, false),
        ];
        DiplomaDocumentDto[] files =
        [
            new(Guid.NewGuid(), DiplomaDocumentKind.ExternalReview, 2, "second.pdf", "/second", 1, time.AddHours(1), first),
            new(Guid.NewGuid(), DiplomaDocumentKind.ExternalReview, 2, "approved.pdf", "/approved", 1, time.AddHours(2), second),
            new(Guid.NewGuid(), DiplomaDocumentKind.ExternalReview, 1, "first.pdf", "/first", 1, time, first),
            new(Guid.NewGuid(), DiplomaDocumentKind.ExternalReview, 1, "orphan.pdf", "/orphan", 1, time, Guid.NewGuid()),
        ];

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.Build(
            null, new MyDiplomaHistoryDto([], [], [], attempts), new DiplomaDocumentsBundleDto([], null, null, null, files));

        Assert.Collection(events,
            item =>
            {
                Assert.Equal(StudentTimelineTone.Danger, item.Tone);
                Assert.Equal("Revise", item.Comment);
                Assert.Equal(new[] { "first.pdf", "second.pdf" }, item.Files.Select(file => file.FileName));
                Assert.Equal(new[] { "/first", "/second" }, item.Files.Select(file => file.ViewUrl));
            },
            item =>
            {
                Assert.Equal(StudentTimelineTone.Success, item.Tone);
                Assert.Equal("approved.pdf", Assert.Single(item.Files).FileName);
            });
    }

    [Fact]
    public void Build_LegacyDocumentBundle_EnumeratesEachDocumentKindOnce()
    {
        DateTimeOffset time = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        DiplomaDocumentDto File(DiplomaDocumentKind kind, string name, int hour) =>
            new(Guid.NewGuid(), kind, 1, name, "/" + name, 1, time.AddHours(hour), null);
        DiplomaDocumentsBundleDto bundle = new(
            [File(DiplomaDocumentKind.StudentWork, "work", 0)],
            File(DiplomaDocumentKind.SupervisorFeedback, "feedback", 1),
            File(DiplomaDocumentKind.ExternalReview, "review", 2),
            File(DiplomaDocumentKind.AntiPlagiarismReport, "report", 3));

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.Build(null, null, bundle);

        Assert.Equal(new[] { "Завантажено роботу v1", "Додано відгук керівника", "Додано рецензію", "Додано звіт антиплагіату" },
            events.Select(item => item.Title));
        Assert.All(events, item => Assert.Equal(StudentTimelineTone.Info, item.Tone));
    }

    [Fact]
    public void WithDefenceDate_IncompletePreference_DoesNotInventRequestAndPinsConfirmation()
    {
        DateTimeOffset time = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        IReadOnlyList<StudentTimelineEventDto> timeline = StudentTimelineBuilder.Build(
            new MyDiplomaAssignmentsDto("Supervisor", Guid.NewGuid(), SupervisorAssignmentStatus.Rejected, null, null),
            null, null);

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.WithDefenceDate(
            timeline, new DateOnly(2027, 1, 1), null, new DateOnly(2027, 1, 2));

        Assert.Collection(events,
            first =>
            {
                Assert.True(first.PinToStart);
                Assert.Equal(StudentTimelineTone.Danger, first.Tone);
            },
            last =>
            {
                Assert.True(last.PinToEnd);
                Assert.Equal("02.01.2027", last.Detail);
            });
        Assert.Empty(StudentTimelineBuilder.WithDefenceDate([], null, time, null));
    }

    [Fact]
    public void Build_CommentsContainingStructuredReason_AvoidsDuplicatesButPreservesIndependentComments()
    {
        DateTimeOffset time = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        MyDiplomaHistoryDto history = new([], [],
            [
                new("Reviewer", "Причина: потрібні зміни", time),
                new("Reviewer", "  Окреме уточнення  ", time.AddMinutes(1)),
            ],
            [new(Guid.NewGuid(), AdmissionStep.FormattingReview, 1, CheckpointOutcome.NotApproved,
                "потрібні зміни", "Reviewer", time, true)]);

        IReadOnlyList<StudentTimelineEventDto> events = StudentTimelineBuilder.Build(null, history, null);

        StudentTimelineEventDto comment = Assert.Single(events, item => item.Title == "Коментар");
        Assert.Equal("Окреме уточнення", comment.Comment);
        Assert.Equal("Reviewer", comment.ActorName);
        Assert.True(events[0].IsSecretaryOverride);
    }
}
