using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Domain.Tests.Services;

public sealed class ReviewerAssignmentServiceTests
{
    private readonly ReviewerAssignmentService _service = new();

    [Fact]
    public void Assign_WhenAdmitted_Throws()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.AdmissionStatus = DiplomaAdmissionStatus.Admitted;

        Assert.Throws<DomainException>(() =>
            _service.Assign(diploma, CreateSession(), Guid.NewGuid(), []));
    }

    [Fact]
    public void Assign_WhenSessionArchived_Throws()
    {
        Diploma diploma = CreateTopicApprovedDiploma();

        DefenceSession session = CreateSession();
        session.Status = DefenceSessionStatus.Archived;

        Assert.Throws<DomainException>(() =>
            _service.Assign(diploma, session, Guid.NewGuid(), []));
    }

    [Fact]
    public void Assign_WhenTopicApproved_SetsReviewerWithoutAdmissionStep()
    {
        Diploma diploma = CreateTopicApprovedDiploma();

        var reviewerId = Guid.NewGuid();
        _service.Assign(diploma, CreateSession(), reviewerId, []);

        Assert.Equal(reviewerId, diploma.ReviewerId);
        Assert.Equal(ReviewAssignmentStatus.Assigned, diploma.ReviewAssignmentStatus);
        Assert.Null(diploma.CurrentAdmissionStep);
    }

    [Fact]
    public void Assign_WhenWorkInProgress_SetsReviewer()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.LifecycleStatus = DiplomaLifecycleStatus.WorkInProgressByStudent;

        var reviewerId = Guid.NewGuid();
        _service.Assign(diploma, CreateSession(), reviewerId, []);

        Assert.Equal(reviewerId, diploma.ReviewerId);
        Assert.Equal(ReviewAssignmentStatus.Assigned, diploma.ReviewAssignmentStatus);
    }

    [Fact]
    public void Assign_WhenAdmissionStartedAndReady_SetsExternalReviewStep()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress;
        diploma.CurrentAdmissionStep = AdmissionStep.ReviewerAssignment;

        List<DiplomaAdmissionStepAttempt> attempts =
        [
            CreatePassing(AdmissionStep.SupervisorFeedback),
            CreatePassing(AdmissionStep.FormattingReview),
            CreatePassing(AdmissionStep.AntiPlagiarismClearance),
        ];

        var reviewerId = Guid.NewGuid();
        _service.Assign(diploma, CreateSession(), reviewerId, attempts);

        Assert.Equal(reviewerId, diploma.ReviewerId);
        Assert.Equal(ReviewAssignmentStatus.Assigned, diploma.ReviewAssignmentStatus);
        Assert.Equal(AdmissionStep.ExternalReview, diploma.CurrentAdmissionStep);
    }

    [Fact]
    public void Assign_WhenAlreadyAssigned_AllowsReassignment()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        diploma.ReviewerId = Guid.NewGuid();

        var reviewerId = Guid.NewGuid();
        _service.Assign(diploma, CreateSession(), reviewerId, []);

        Assert.Equal(reviewerId, diploma.ReviewerId);
        Assert.Equal(ReviewAssignmentStatus.Assigned, diploma.ReviewAssignmentStatus);
    }

    [Fact]
    public void Assign_WhenSupervisorNotConfirmed_Throws()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending;
        diploma.SupervisorId = null;

        DomainException exception = Assert.Throws<DomainException>(() =>
            _service.Assign(diploma, CreateSession(), Guid.NewGuid(), []));

        Assert.Contains("керівника", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Assign_WhenCompleted_Throws()
    {
        Diploma diploma = CreateTopicApprovedDiploma();
        diploma.ReviewAssignmentStatus = ReviewAssignmentStatus.Completed;

        Assert.Throws<DomainException>(() =>
            _service.Assign(diploma, CreateSession(), Guid.NewGuid(), []));
    }

    private static Diploma CreateTopicApprovedDiploma() =>
        new()
        {
            LifecycleStatus = DiplomaLifecycleStatus.TopicApproved,
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewAssignmentStatus = ReviewAssignmentStatus.NotAssigned,
            CurrentAdmissionStep = null,
        };

    private static DiplomaAdmissionStepAttempt CreatePassing(AdmissionStep step) =>
        new()
        {
            Id = Guid.NewGuid(),
            Step = step,
            AttemptNumber = 1,
            Outcome = CheckpointOutcome.Approved,
            RecordedById = Guid.NewGuid(),
            RecordedAt = DateTimeOffset.UtcNow,
        };

    private static DefenceSession CreateSession() => new()
    {
        Status = DefenceSessionStatus.Active,
    };
}

public sealed class DiplomaAdmissionServiceTests
{
    private readonly DiplomaAdmissionService _service = new();

    [Fact]
    public void Admit_WhenReady_SetsAdmittedWithoutDate()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
        };

        _service.Admit(diploma, CreateSession(), DiplomaLifecycleStatus.ReadyForAdmission);

        Assert.Equal(DiplomaAdmissionStatus.Admitted, diploma.AdmissionStatus);
        Assert.Null(diploma.DefenceDate);
    }

    [Fact]
    public void Admit_WhenNotReady_Throws()
    {
        Diploma diploma = new();

        Assert.Throws<DomainException>(() =>
            _service.Admit(
                diploma,
                CreateSession(),
                DiplomaLifecycleStatus.DocumentsInProgress));
    }

    [Fact]
    public void Admit_WhenSessionArchived_Throws()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
        };

        DefenceSession session = CreateSession();
        session.Status = DefenceSessionStatus.Archived;

        Assert.Throws<DomainException>(() =>
            _service.Admit(
                diploma,
                session,
                DiplomaLifecycleStatus.ReadyForAdmission));
    }

    [Fact]
    public void Admit_WhenAlreadyAdmitted_Throws()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
        };

        Assert.Throws<DomainException>(() =>
            _service.Admit(
                diploma,
                CreateSession(),
                DiplomaLifecycleStatus.ReadyForAdmission));
    }

    [Fact]
    public void ConfirmDefenceDate_WhenAdmittedAndAvailable_SetsDate()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
        };

        DateOnly defenceDate = new(2026, 6, 20);
        _service.ConfirmDefenceDate(
            diploma,
            CreateSession(),
            defenceDate,
            [new DefenceDateOption { Date = defenceDate }]);

        Assert.Equal(defenceDate, diploma.DefenceDate);
    }

    [Fact]
    public void ConfirmDefenceDate_WhenDateUnavailable_Throws()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
        };

        Assert.Throws<DomainException>(() =>
            _service.ConfirmDefenceDate(
                diploma,
                CreateSession(),
                new DateOnly(2026, 6, 20),
                [new DefenceDateOption { Date = new DateOnly(2026, 6, 21) }]));
    }

    [Fact]
    public void ConfirmDefenceDate_WhenNotAdmitted_Throws()
    {
        Diploma diploma = new()
        {
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
        };

        Assert.Throws<DomainException>(() =>
            _service.ConfirmDefenceDate(
                diploma,
                CreateSession(),
                new DateOnly(2026, 6, 20),
                [new DefenceDateOption { Date = new DateOnly(2026, 6, 20) }]));
    }

    private static DefenceSession CreateSession() => new()
    {
        Status = DefenceSessionStatus.Active,
    };
}
