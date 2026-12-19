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

public sealed class AdmissionRecipientScopeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publish_Admitted_NotifiesStudentSupervisorAndAvailableSecretary(bool hasSecretary)
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid secretary = Guid.NewGuid();
        Guid session = Guid.NewGuid();
        var users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) => method.Name switch
        {
            nameof(IUserDisplayQueries.LoadUsersAsync) => LoadUsers(args),
            nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) =>
                Task.FromResult(new Dictionary<Guid, StudentDisplayInfo>()),
            nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
            _ => throw new InvalidOperationException(method.Name),
        });
        Task<Dictionary<Guid, ApplicationUser>> LoadUsers(object?[] args)
        {
            var requested = Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0]);
            HashSet<Guid> expected = [student, supervisor];
            if (hasSecretary)
            {
                expected.Add(secretary);
            }

            Assert.True(expected.SetEquals(requested));
            return Task.FromResult(Users(hasSecretary));
        }

        Dictionary<Guid, ApplicationUser> Users(bool includeSecretary)
        {
            Dictionary<Guid, ApplicationUser> result = new()
            {
                [student] = new() { Email = "student@example.invalid" },
                [supervisor] = new() { Email = "supervisor@example.invalid" },
            };
            if (includeSecretary)
            {
                result[secretary] = new() { Email = "secretary@example.invalid" };
            }

            return result;
        }

        var roles = WorkflowBoundaryTests.Stub.Make<IAnnualRoleQueries>((method, args) =>
        {
            Assert.Equal(nameof(IAnnualRoleQueries.GetEmployeeIdForSessionRoleAsync), method.Name);
            Assert.Equal(session, args[0]);
            Assert.Equal(AnnualRoleType.ExamCommissionSecretary, args[1]);
            return Task.FromResult<Guid?>(hasSecretary ? secretary : null);
        });
        Sink sink = new();
        DiplomaStatusNotificationPublisher publisher = new(sink, users, roles,
            Microsoft.Extensions.Options.Options.Create(new MailOptions { Enabled = true }),
            Microsoft.Extensions.Options.Options.Create(new BootstrapOptions()), NullLogger<DiplomaStatusNotificationPublisher>.Instance);

        await publisher.PublishAsync(new(DiplomaStatusNotificationKind.DiplomaAdmitted, Guid.NewGuid(), session, student,
            SupervisorId: supervisor));

        string[] expected = hasSecretary
            ? ["student@example.invalid", "supervisor@example.invalid", "secretary@example.invalid"]
            : ["student@example.invalid", "supervisor@example.invalid"];
        Assert.Equal(expected.Order(), Assert.Single(sink.Messages).To.Order());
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
}
