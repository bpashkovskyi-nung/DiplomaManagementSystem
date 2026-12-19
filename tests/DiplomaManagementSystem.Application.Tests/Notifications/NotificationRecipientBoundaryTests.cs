using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;

using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaManagementSystem.Application.Tests.Notifications;

public sealed class NotificationRecipientBoundaryTests
{
    [Fact]
    public async Task Publish_OverriddenSamePerson_DeduplicatesAndPropagatesTransportFailure()
    {
        Guid person = Guid.NewGuid();
        Guid student = Guid.NewGuid();
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) => Task.FromResult(
                new Dictionary<Guid, StudentDisplayInfo> { [student] = new("Student", "Group") }),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(
                new Dictionary<Guid, string> { [person] = "Supervisor" }),
            nameof(IUserDisplayQueries.LoadUsersAsync) => LoadUsers(args),
            _ => throw new InvalidOperationException(method.Name),
        });
        Task<Dictionary<Guid, ApplicationUser>> LoadUsers(object?[] args)
        {
            var ids = Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0]);
            Assert.Equal(2, ids.Count);
            return Task.FromResult(new Dictionary<Guid, ApplicationUser>
            {
                [person] = new() { Id = person, Email = " supervisor@example.invalid " },
                [student] = new() { Id = student, Email = " " },
            });
        }

        Sender sender = new();
        var publisher = new DiplomaStatusNotificationPublisher(sender, users, null!,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true }),
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()),
            NullLogger<DiplomaStatusNotificationPublisher>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(
            new DiplomaStatusNotification(DiplomaStatusNotificationKind.SupervisorOverridden,
                Guid.NewGuid(), Guid.NewGuid(), student, SupervisorId: person, PreviousSupervisorId: person)));

        EmailMessage message = Assert.IsType<EmailMessage>(sender.Message);
        Assert.Equal("supervisor@example.invalid", Assert.Single(message.To));
        Assert.Contains("змінено керівника", message.Subject);
    }

    private sealed class Sender : IEmailSender
    {
        public EmailMessage? Message { get; private set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Message = message;
            throw new InvalidOperationException("test transport failure");
        }
    }
}
