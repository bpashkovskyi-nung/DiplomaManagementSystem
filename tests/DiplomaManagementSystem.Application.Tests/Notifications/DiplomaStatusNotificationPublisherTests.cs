using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class DiplomaStatusNotificationPublisherTests
{
    private static readonly Guid StudentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SupervisorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid HeadId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid FormattingReviewerId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid AntiPlagiarismOfficerId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid SecretaryId = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private static readonly Guid ReviewerId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid DiplomaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SessionId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [Fact]
    public async Task Publish_WhenDisabled_DoesNotSend()
    {
        FakeEmailSender sender = new();
        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail => mail.Enabled = false);

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.SupervisorSelected,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId));

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Publish_WhenRecipientIsMissingOrHasNoEmail_DoesNotSend()
    {
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[StudentId] = CreateUser(StudentId, "  ", "Студент");
        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail => mail.Enabled = true,
            users);

        await publisher.PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.SupervisorConfirmed,
            DiplomaId,
            SessionId,
            StudentId));

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Publish_WhenNotificationHasNoRecipients_DoesNotSend()
    {
        FakeEmailSender sender = new();
        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail => mail.Enabled = true);

        await publisher.PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.SupervisorSelected,
            DiplomaId,
            SessionId,
            StudentId));

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Publish_SupervisorSelected_SendsToSupervisor_WithAdminBcc()
    {
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[SupervisorId] = CreateUser(SupervisorId, "supervisor@nung.edu.ua", "Петренко Петро");
        users.StudentDisplays[StudentId] = new StudentDisplayInfo("Іваненко Іван Іванович", "КІ-23-1");

        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail =>
            {
                mail.Enabled = true;
                mail.BccAdmin = true;
                mail.BccAdminEmail = "admin@nung.edu.ua";
                mail.AppBaseUrl = "https://alma.example";
            },
            users);

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.SupervisorSelected,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Equal(["supervisor@nung.edu.ua"], message.To);
        Assert.Equal(["admin@nung.edu.ua"], message.Bcc);
        Assert.Contains("Іваненко Іван Іванович (група КІ-23-1)", message.Body, StringComparison.Ordinal);
        Assert.Contains("Студент: Іваненко Іван Іванович", message.Body, StringComparison.Ordinal);
        Assert.Contains("Група: КІ-23-1", message.Body, StringComparison.Ordinal);
        Assert.Contains("Керівник: Петренко Петро", message.Body, StringComparison.Ordinal);
        Assert.Contains("https://alma.example", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_TopicApprovedBySupervisor_IncludesDepartmentHead()
    {
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[StudentId] = CreateUser(StudentId, "student@nung.edu.ua", "Студент");
        users.Users[HeadId] = CreateUser(HeadId, "head@nung.edu.ua", "Зав");

        FakeAnnualRoleQueries roles = new();
        roles.SessionRoleEmployees[(SessionId, AnnualRoleType.DepartmentHead)] = HeadId;

        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail =>
            {
                mail.Enabled = true;
                mail.BccAdmin = false;
            },
            users,
            roles);

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedBySupervisor,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                TopicTitle: "Тема"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Equal(2, message.To.Count);
        Assert.Contains("student@nung.edu.ua", message.To);
        Assert.Contains("head@nung.edu.ua", message.To);
        Assert.Null(message.Bcc);
        Assert.Contains("Тема", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_CheckpointFailed_NotifiesStudentAndSupervisor()
    {
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[StudentId] = CreateUser(StudentId, "student@nung.edu.ua", "Студент");
        users.Users[SupervisorId] = CreateUser(SupervisorId, "supervisor@nung.edu.ua", "Керівник");

        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail =>
            {
                mail.Enabled = true;
                mail.BccAdmin = true;
                mail.BccAdminEmail = string.Empty;
            },
            users,
            bootstrapAdminEmail: "bootstrap-admin@nung.edu.ua");

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.AdmissionCheckpointCompleted,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                AdmissionStep: AdmissionStep.ExternalReview,
                CheckpointPassed: false,
                Detail: "Потрібні правки"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Contains("student@nung.edu.ua", message.To);
        Assert.Contains("supervisor@nung.edu.ua", message.To);
        Assert.Equal(["bootstrap-admin@nung.edu.ua"], message.Bcc);
        Assert.Contains("не пройдено", message.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secretary@nung.edu.ua", message.To);
    }

    [Fact]
    public async Task Publish_SupervisorFeedbackPassed_NotifiesFormattingReviewer()
    {
        EmailMessage message = await PublishCheckpointAsync(
            AdmissionStep.SupervisorFeedback,
            reviewerAssigned: false);

        Assert.Contains("student@nung.edu.ua", message.To);
        Assert.Contains("formatting@nung.edu.ua", message.To);
        Assert.DoesNotContain("supervisor@nung.edu.ua", message.To);
        Assert.Contains("Нормоконтролер має перевірити оформлення", message.Body, StringComparison.Ordinal);
        Assert.Contains("потрібен нормоконтроль", message.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_FormattingReviewPassed_NotifiesAntiPlagiarismOfficer()
    {
        EmailMessage message = await PublishCheckpointAsync(
            AdmissionStep.FormattingReview,
            reviewerAssigned: false);

        Assert.Contains("antiplagiarism@nung.edu.ua", message.To);
        Assert.Contains("антиплагіат", message.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Publish_AntiPlagiarismPassed_WhenReviewerAssigned_NotifiesReviewer()
    {
        EmailMessage message = await PublishCheckpointAsync(
            AdmissionStep.AntiPlagiarismClearance,
            reviewerAssigned: true);

        Assert.Contains("reviewer@nung.edu.ua", message.To);
        Assert.DoesNotContain("secretary@nung.edu.ua", message.To);
        Assert.Contains("Рецензент має підготувати рецензію", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_AntiPlagiarismPassed_WhenReviewerMissing_NotifiesSecretary()
    {
        EmailMessage message = await PublishCheckpointAsync(
            AdmissionStep.AntiPlagiarismClearance,
            reviewerAssigned: false);

        Assert.Contains("secretary@nung.edu.ua", message.To);
        Assert.Contains("призначити рецензента", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_ExternalReviewPassed_NotifiesSecretaryToAdmit()
    {
        EmailMessage message = await PublishCheckpointAsync(
            AdmissionStep.ExternalReview,
            reviewerAssigned: false);

        Assert.Contains("secretary@nung.edu.ua", message.To);
        Assert.Contains("допуск до захисту", message.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Publish_TopicApprovedByHead_WhenReviewerMissing_NotifiesSecretary()
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedByHead,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                TopicTitle: "Тема"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Contains("student@nung.edu.ua", message.To);
        Assert.Contains("supervisor@nung.edu.ua", message.To);
        Assert.Contains("secretary@nung.edu.ua", message.To);
        Assert.Contains("призначити рецензента", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_TopicApprovedByHead_WhenReviewerAssigned_SkipsSecretary()
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.TopicApprovedByHead,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                ReviewerId: ReviewerId,
                TopicTitle: "Тема",
                ReviewerAssigned: true));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.DoesNotContain("secretary@nung.edu.ua", message.To);
        Assert.DoesNotContain("reviewer@nung.edu.ua", message.To);
    }

    [Fact]
    public async Task Publish_DefenceDateRequested_NotifiesSecretary()
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.DefenceDateRequested,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                Detail: "12.06.2026"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Equal(["secretary@nung.edu.ua"], message.To);
        Assert.Contains("Запрошена дата: 12.06.2026", message.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DiplomaStatusNotificationKind.SupervisorRejected, "керівника відхилено", "відхилив(ла) запит на керівництво")]
    [InlineData(DiplomaStatusNotificationKind.TopicRejectedBySupervisor, "тему відхилено керівником", "відхилив(ла) тему")]
    [InlineData(DiplomaStatusNotificationKind.TopicRejectedByHead, "тему відхилено завідувачем", "Завідувач кафедри відхилив тему")]
    public async Task Publish_RejectionKinds_SendReasonToStudent(
        DiplomaStatusNotificationKind kind,
        string subjectText,
        string bodyText)
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(new DiplomaStatusNotification(
            kind,
            DiplomaId,
            SessionId,
            StudentId,
            SupervisorId: SupervisorId,
            Detail: "Потрібно виправити формулювання"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Contains("student@nung.edu.ua", message.To);
        if (kind == DiplomaStatusNotificationKind.TopicRejectedByHead)
        {
            Assert.Contains("supervisor@nung.edu.ua", message.To);
            Assert.Equal(2, message.To.Count);
        }
        else
        {
            Assert.Equal(1, message.To.Count);
        }

        Assert.Contains(subjectText, message.Subject, StringComparison.Ordinal);
        Assert.Contains(bodyText, message.Body, StringComparison.Ordinal);
        Assert.Contains("Причина: Потрібно виправити формулювання", message.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AdmissionStep.SupervisorFeedback, "supervisor@nung.edu.ua")]
    [InlineData(AdmissionStep.FormattingReview, "formatting@nung.edu.ua")]
    [InlineData(AdmissionStep.AntiPlagiarismClearance, "antiplagiarism@nung.edu.ua")]
    [InlineData(AdmissionStep.ExternalReview, "reviewer@nung.edu.ua")]
    public async Task Publish_AdmissionCorrectionSubmitted_NotifiesCurrentActor(
        AdmissionStep step,
        string recipient)
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted,
            DiplomaId,
            SessionId,
            StudentId,
            SupervisorId: SupervisorId,
            ReviewerId: ReviewerId,
            AdmissionStep: step));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Contains(recipient, message.To);
        Assert.Contains("виправлену роботу", message.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Publish_SupervisorOverridden_NotifiesDistinctPreviousSupervisor()
    {
        Guid previousSupervisorId = Guid.NewGuid();
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[StudentId] = CreateUser(StudentId, "student@nung.edu.ua", "Студент");
        users.Users[SupervisorId] = CreateUser(SupervisorId, "supervisor@nung.edu.ua", "Новий керівник");
        users.Users[previousSupervisorId] = CreateUser(previousSupervisorId, "previous@nung.edu.ua", "Попередній керівник");
        users.StudentDisplays[StudentId] = new StudentDisplayInfo("Студент", "КН-23-1");
        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail => mail.Enabled = true,
            users);

        await publisher.PublishAsync(new DiplomaStatusNotification(
            DiplomaStatusNotificationKind.SupervisorOverridden,
            DiplomaId,
            SessionId,
            StudentId,
            SupervisorId: SupervisorId,
            PreviousSupervisorId: previousSupervisorId,
            Detail: "Перерозподіл навантаження"));

        EmailMessage message = Assert.Single(sender.Sent);
        Assert.Equal(3, message.To.Count);
        Assert.Contains("student@nung.edu.ua", message.To);
        Assert.Contains("supervisor@nung.edu.ua", message.To);
        Assert.Contains("previous@nung.edu.ua", message.To);
        Assert.Contains("Підстава: Перерозподіл навантаження", message.Body, StringComparison.Ordinal);
    }

    private static async Task<EmailMessage> PublishCheckpointAsync(AdmissionStep step, bool reviewerAssigned)
    {
        (FakeEmailSender sender, DiplomaStatusNotificationPublisher publisher) = CreateWorkflowPublisher();

        await publisher.PublishAsync(
            new DiplomaStatusNotification(
                DiplomaStatusNotificationKind.AdmissionCheckpointCompleted,
                DiplomaId,
                SessionId,
                StudentId,
                SupervisorId: SupervisorId,
                ReviewerId: reviewerAssigned ? ReviewerId : null,
                AdmissionStep: step,
                CheckpointPassed: true,
                ReviewerAssigned: reviewerAssigned));

        return Assert.Single(sender.Sent);
    }

    private static (FakeEmailSender Sender, DiplomaStatusNotificationPublisher Publisher) CreateWorkflowPublisher()
    {
        FakeEmailSender sender = new();
        FakeUserDisplayQueries users = new();
        users.Users[StudentId] = CreateUser(StudentId, "student@nung.edu.ua", "Студент");
        users.Users[SupervisorId] = CreateUser(SupervisorId, "supervisor@nung.edu.ua", "Керівник");
        users.Users[FormattingReviewerId] = CreateUser(FormattingReviewerId, "formatting@nung.edu.ua", "Нормоконтролер");
        users.Users[AntiPlagiarismOfficerId] = CreateUser(AntiPlagiarismOfficerId, "antiplagiarism@nung.edu.ua", "Антиплагіат");
        users.Users[SecretaryId] = CreateUser(SecretaryId, "secretary@nung.edu.ua", "Секретар");
        users.Users[ReviewerId] = CreateUser(ReviewerId, "reviewer@nung.edu.ua", "Рецензент");

        FakeAnnualRoleQueries roles = new();
        roles.SessionRoleEmployees[(SessionId, AnnualRoleType.FormattingReviewer)] = FormattingReviewerId;
        roles.SessionRoleEmployees[(SessionId, AnnualRoleType.AntiPlagiarismOfficer)] = AntiPlagiarismOfficerId;
        roles.SessionRoleEmployees[(SessionId, AnnualRoleType.ExamCommissionSecretary)] = SecretaryId;

        DiplomaStatusNotificationPublisher publisher = CreatePublisher(
            sender,
            mail =>
            {
                mail.Enabled = true;
                mail.BccAdmin = false;
            },
            users,
            roles);

        return (sender, publisher);
    }

    private static DiplomaStatusNotificationPublisher CreatePublisher(
        FakeEmailSender sender,
        Action<MailOptions> configureMail,
        FakeUserDisplayQueries? users = null,
        FakeAnnualRoleQueries? roles = null,
        string bootstrapAdminEmail = "admin@nung.edu.ua")
    {
        MailOptions mail = new();
        configureMail(mail);

        return new DiplomaStatusNotificationPublisher(
            sender,
            users ?? new FakeUserDisplayQueries(),
            roles ?? new FakeAnnualRoleQueries(),
            Microsoft.Extensions.Options.Options.Create(mail),
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions { AdminEmail = bootstrapAdminEmail }),
            NullLogger<DiplomaStatusNotificationPublisher>.Instance);
    }

    private static ApplicationUser CreateUser(Guid id, string email, string fullName) =>
        new()
        {
            Id = id,
            Email = email,
            UserName = email,
            FullName = fullName,
        };

    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUserDisplayQueries : IUserDisplayQueries
    {
        public Dictionary<Guid, ApplicationUser> Users { get; } = [];

        public Task<Dictionary<Guid, ApplicationUser>> LoadUsersAsync(
            IReadOnlyCollection<Guid> userIds,
            CancellationToken cancellationToken = default)
        {
            Dictionary<Guid, ApplicationUser> result = [];
            foreach (Guid id in userIds)
            {
                if (Users.TryGetValue(id, out ApplicationUser? user))
                {
                    result[id] = user;
                }
            }

            return Task.FromResult(result);
        }

        public Dictionary<Guid, StudentDisplayInfo> StudentDisplays { get; } = [];

        public Task<Dictionary<Guid, string>> LoadFullNamesAsync(
            IReadOnlyCollection<Guid> userIds,
            CancellationToken cancellationToken = default)
        {
            Dictionary<Guid, string> result = [];
            foreach (Guid id in userIds)
            {
                if (Users.TryGetValue(id, out ApplicationUser? user)
                    && !string.IsNullOrWhiteSpace(user.FullName))
                {
                    result[id] = user.FullName;
                }
            }

            return Task.FromResult(result);
        }

        public Task<Dictionary<Guid, string>> LoadStudyGroupNamesAsync(
            IReadOnlyCollection<Guid> studyGroupIds,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Dictionary<Guid, StudentDisplayInfo>> LoadStudentDisplaysAsync(
            IReadOnlyCollection<Guid> studentIds,
            CancellationToken cancellationToken = default)
        {
            Dictionary<Guid, StudentDisplayInfo> result = [];
            foreach (Guid id in studentIds)
            {
                if (StudentDisplays.TryGetValue(id, out StudentDisplayInfo? display))
                {
                    result[id] = display;
                }
            }

            return Task.FromResult(result);
        }

        public Task<List<UserOption>> LoadEmployeeOptionsForDepartmentAsync(
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> IsActiveDepartmentEmployeeAsync(
            Guid userId,
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<StudentStorageContext?> GetStudentStorageContextAsync(
            Guid studentId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    private sealed class FakeAnnualRoleQueries : IAnnualRoleQueries
    {
        public Dictionary<(Guid SessionId, AnnualRoleType Role), Guid> SessionRoleEmployees { get; } = [];

        public Task<List<Guid>> GetSessionIdsAsync(
            Guid employeeId,
            AnnualRoleType roleType,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> HasRoleForSessionAsync(
            Guid employeeId,
            Guid defenceSessionId,
            AnnualRoleType roleType,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> CanAccessSessionAsSecretaryAsync(
            Guid userId,
            Guid defenceSessionId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<List<SecretarySessionRow>> ListAccessibleSecretarySessionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Guid?> GetEmployeeIdForSessionRoleAsync(
            Guid defenceSessionId,
            AnnualRoleType roleType,
            CancellationToken cancellationToken = default)
        {
            Guid? id = SessionRoleEmployees.TryGetValue((defenceSessionId, roleType), out Guid employeeId)
                ? employeeId
                : null;
            return Task.FromResult(id);
        }
    }
}
