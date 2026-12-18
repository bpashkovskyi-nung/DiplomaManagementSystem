using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Identity.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student.Contracts;
using DiplomaManagementSystem.Application.Student.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class ConcurrentSupervisorCapacityTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task ConfirmStudent_ConcurrentLastSlot_ConfirmsOnlyOne()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using var factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid secondDiplomaId;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            await services.GetRequiredService<IEmployeeWorkloadLimitAdminService>().SetLimitAsync(
                new SetEmployeeWorkloadLimitDto(scenario.SessionId, scenario.GroupId, scenario.SupervisorId, 1, null));
            ApplicationUser student = await services.GetRequiredService<IUserProvisioningService>().CreateStudentAsync(
                "Concurrent Student", $"concurrent.{Guid.NewGuid():N}@example.invalid", scenario.SessionId, scenario.GroupId);
            IApplicationDbContext db = services.GetRequiredService<IApplicationDbContext>();
            Diploma diploma = new DiplomaCreationService().CreateForStudents(
                [new DiplomaStudentCandidate(student.Id, UserKind.Student)], scenario.SessionId, new HashSet<Guid>()).Single();
            db.Diplomas.Add(diploma);
            await db.SaveChangesAsync();
            secondDiplomaId = diploma.Id;
            IStudentDiplomaService students = services.GetRequiredService<IStudentDiplomaService>();
            await students.SelectSupervisorAsync(scenario.StudentId, new SelectSupervisorDto(scenario.DiplomaId, scenario.SupervisorId));
            await students.SelectSupervisorAsync(student.Id, new SelectSupervisorDto(secondDiplomaId, scenario.SupervisorId));
        }

        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Confirm(Guid id)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ISupervisorWorkflowService workflow = scope.ServiceProvider.GetRequiredService<ISupervisorWorkflowService>();
            await start.Task;
            try
            {
                await workflow.ConfirmStudentAsync(scenario.SupervisorId, id);
            }
            catch (DomainException)
            {
                // A competing confirmation can reject this pending assignment.
            }
        }

        Task first = Confirm(scenario.DiplomaId);
        Task second = Confirm(secondDiplomaId);
        start.SetResult();
        await Task.WhenAll(first, second);

        await using AsyncServiceScope readScope = provider.CreateAsyncScope();
        IApplicationDbContext read = readScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var states = await read.Diplomas.AsNoTracking()
            .Where(d => d.Id == scenario.DiplomaId || d.Id == secondDiplomaId)
            .Select(d => d.SupervisorAssignmentStatus).ToListAsync();
        Assert.Equal(2, states.Count);
        Assert.Single(states, status => status == SupervisorAssignmentStatus.Confirmed);
    }
}
