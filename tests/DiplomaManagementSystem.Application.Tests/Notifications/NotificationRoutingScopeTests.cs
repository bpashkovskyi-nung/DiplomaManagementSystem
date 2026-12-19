using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class NotificationRoutingScopeTests
{
    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback)]
    [InlineData(AdmissionStep.FormattingReview)]
    [InlineData(AdmissionStep.AntiPlagiarismClearance)]
    [InlineData(AdmissionStep.ExternalReview)]
    public async Task Publish_CorrectionMissingResponsibleActor_DoesNotSend(AdmissionStep step)
    {
        Guid session = Guid.NewGuid();
        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetEmployeeIdForSessionRoleAsync), method.Name);
            Assert.Equal(session, args[0]);
            return Task.FromResult<Guid?>(null);
        });
        var sender = new RecordingSender();
        var publisher = CreatePublisher(sender, null!, roles);

        await publisher.PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted,
            Guid.NewGuid(), session, Guid.NewGuid(), AdmissionStep: step));

        Assert.Empty(sender.Messages);
    }

    [Fact]
    public async Task Publish_SupervisorApproval_UsesHeadFromRequestedSessionAndDeduplicatesStudent()
    {
        Guid session = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetEmployeeIdForSessionRoleAsync), method.Name);
            Assert.Equal(session, args[0]);
            Assert.Equal(AnnualRoleType.DepartmentHead, args[1]);
            return Task.FromResult<Guid?>(student);
        });
        var users = CreateUsers(student);
        var sender = new RecordingSender();

        await CreatePublisher(sender, users, roles).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.TopicApprovedBySupervisor, Guid.NewGuid(), session, student));

        EmailMessage message = Assert.Single(sender.Messages);
        Assert.Equal("student@example.invalid", Assert.Single(message.To));
    }

    [Fact]
    public async Task Publish_ReviewerAssignedWithSharedSupervisor_SendsOncePerUser()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        var users = CreateUsers(student, supervisor);
        var sender = new RecordingSender();

        await CreatePublisher(sender, users, null!).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.ReviewerAssigned, Guid.NewGuid(), Guid.NewGuid(), student,
            SupervisorId: supervisor, ReviewerId: supervisor));

        EmailMessage message = Assert.Single(sender.Messages);
        Assert.Equal(2, message.To.Count);
        Assert.Contains("student@example.invalid", message.To);
        Assert.Contains("supervisor@example.invalid", message.To);
    }

    [Fact]
    public async Task Publish_PassedAntiPlagiarism_UsesRequestedSessionSecretaryWhenReviewerUnassigned()
    {
        Guid session = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        Guid secretary = Guid.NewGuid();
        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetEmployeeIdForSessionRoleAsync), method.Name);
            Assert.Equal(session, args[0]);
            Assert.Equal(AnnualRoleType.ExamCommissionSecretary, args[1]);
            return Task.FromResult<Guid?>(secretary);
        });
        var users = CreateUsers(student, secretary, secretaryId: secretary);
        var sender = new RecordingSender();

        await CreatePublisher(sender, users, roles).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.AdmissionCheckpointCompleted, Guid.NewGuid(), session, student,
            AdmissionStep: AdmissionStep.AntiPlagiarismClearance, CheckpointPassed: true));

        EmailMessage message = Assert.Single(sender.Messages);
        Assert.Equal(2, message.To.Count);
        Assert.Contains("student@example.invalid", message.To);
        Assert.Contains("secretary@example.invalid", message.To);
    }

    [Fact]
    public async Task Publish_CorrectionWithoutStep_HasNoResponsibleActorAndDoesNotSend()
    {
        var sender = new RecordingSender();

        await CreatePublisher(sender, null!, null!).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted,
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), SupervisorId: Guid.NewGuid()));

        Assert.Empty(sender.Messages);
    }

    [Fact]
    public async Task Publish_ReviewerAssignedWithMissingAndBlankEmails_SendsOnlyToValidRecipient()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [student] = new() { Id = student, Email = " student@example.invalid " },
                [supervisor] = new() { Id = supervisor, Email = "  " },
            }),
            nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) =>
                Task.FromResult(new Dictionary<Guid, StudentDisplayInfo>()),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            _ => throw new InvalidOperationException(method.Name),
        });
        var sender = new RecordingSender();

        await CreatePublisher(sender, users, null!).PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.ReviewerAssigned, Guid.NewGuid(), Guid.NewGuid(), student,
            SupervisorId: supervisor, ReviewerId: reviewer));

        EmailMessage message = Assert.Single(sender.Messages);
        Assert.Equal("student@example.invalid", Assert.Single(message.To));
    }

    private static IUserDisplayQueries CreateUsers(Guid student, Guid? other = null, Guid? secretaryId = null)
    {
        Dictionary<Guid, ApplicationUser> users = new()
        {
            [student] = new() { Id = student, Email = "student@example.invalid" },
        };
        if (other.HasValue)
        {
            users[other.Value] = new()
            {
                Id = other.Value,
                Email = secretaryId == other ? "secretary@example.invalid" : "supervisor@example.invalid",
            };
        }

        return WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(users
                .Where(pair => ((IReadOnlyCollection<Guid>)args[0]!).Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value)),
            nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) => Task.FromResult(
                new Dictionary<Guid, StudentDisplayInfo> { [student] = new("Student", "Group") }),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            _ => throw new InvalidOperationException(method.Name),
        });
    }

    private static DiplomaStatusNotificationPublisher CreatePublisher(
        RecordingSender sender, IUserDisplayQueries users, IAnnualRoleQueries roles) =>
        new(sender, users, roles,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true, BccAdmin = false }),
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()),
            NullLogger<DiplomaStatusNotificationPublisher>.Instance);

    private sealed class RecordingSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
