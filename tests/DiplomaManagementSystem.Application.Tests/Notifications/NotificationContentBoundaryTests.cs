using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class NotificationContentBoundaryTests
{
    [Theory]
    [InlineData(DiplomaStatusNotificationKind.TopicSubmitted, "подав(ла) тему на перевірку")]
    [InlineData(DiplomaStatusNotificationKind.WorkReadyDeclared, "оголосив(ла) роботу готовою")]
    public async Task Publish_StudentAction_NotifiesSupervisorWithContext(DiplomaStatusNotificationKind kind, string summary)
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        FakeQueries queries = new(student, supervisor);
        Sink sink = new();
        DiplomaStatusNotificationPublisher publisher = new(sink, queries, null!,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true, AppBaseUrl = "https://example.invalid/" }),
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()), NullLogger<DiplomaStatusNotificationPublisher>.Instance);

        await publisher.PublishAsync(new DiplomaStatusNotification(kind, Guid.NewGuid(), Guid.NewGuid(), student,
            SupervisorId: supervisor, TopicTitle: " Тема "));

        EmailMessage message = Assert.Single(sink.Messages);
        Assert.Equal("supervisor@example.invalid", Assert.Single(message.To));
        Assert.Contains(summary, message.Body, StringComparison.Ordinal);
        Assert.Contains("Студент", message.Body, StringComparison.Ordinal);
        Assert.Contains("https://example.invalid", message.Body, StringComparison.Ordinal);
    }

    private sealed class Sink : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeQueries(Guid student, Guid supervisor) : IUserDisplayQueries
    {
        public Task<Dictionary<Guid, ApplicationUser>> LoadUsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        {
            Assert.Equal(supervisor, Assert.Single(ids));
            return Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [supervisor] = new() { Id = supervisor, Email = "supervisor@example.invalid", FullName = "Керівник" },
            });
        }

        public Task<Dictionary<Guid, StudentDisplayInfo>> LoadStudentDisplaysAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        {
            Assert.Equal(student, Assert.Single(ids));
            return Task.FromResult(new Dictionary<Guid, StudentDisplayInfo> { [student] = new("Студент", "Група") });
        }

        public Task<Dictionary<Guid, string>> LoadFullNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Dictionary<Guid, string> { [supervisor] = "Керівник" });
        public Task<Dictionary<Guid, string>> LoadStudyGroupNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<UserOption>> LoadEmployeeOptionsForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsActiveDepartmentEmployeeAsync(Guid userId, Guid departmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<StudentStorageContext?> GetStudentStorageContextAsync(Guid studentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
