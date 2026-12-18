using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Contracts;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Identity.Contracts;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class ConcurrentReviewerCapacityTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AssignReviewer_ConcurrentLastSlot_AssignsOnlyOne()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using var factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider).SeedFullScenarioAsync();
        Guid secondId;
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            ApplicationUser student = await services.GetRequiredService<IUserProvisioningService>().CreateStudentAsync(
                "Concurrent Reviewer Student", $"reviewer.{Guid.NewGuid():N}@example.invalid", scenario.SessionId, scenario.GroupId);
            IApplicationDbContext db = services.GetRequiredService<IApplicationDbContext>();
            Diploma diploma = new DiplomaCreationService().CreateForStudents(
                [new DiplomaStudentCandidate(student.Id, UserKind.Student)], scenario.SessionId, new HashSet<Guid>()).Single();
            db.Diplomas.Add(diploma);
            await db.SaveChangesAsync();
            secondId = diploma.Id;
            await Support.WorkflowScenarioRunner.RunUpToReviewerAssignmentStepAsync(services, scenario);
            await Support.WorkflowScenarioRunner.RunUpToReviewerAssignmentStepAsync(services,
                scenario with { DiplomaId = secondId, StudentId = student.Id });
            await services.GetRequiredService<IEmployeeWorkloadLimitAdminService>().SetLimitAsync(
                new SetEmployeeWorkloadLimitDto(scenario.SessionId, scenario.GroupId, scenario.ReviewerId, null, 1));
        }

        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Assign(Guid id)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<DiplomaManagementSystem.Application.Secretary.Contracts.ISecretaryDiplomaActionService>();
            await start.Task;
            try
            {
                await service.AssignReviewerAsync(scenario.SecretaryId, scenario.SessionId,
                    new DiplomaManagementSystem.Application.Secretary.Dtos.AssignReviewerDto(id, scenario.ReviewerId));
            }
            catch (DomainException)
            {
                // The competing assignment consumes the last slot.
            }
        }
        Task first = Assign(scenario.DiplomaId);
        Task second = Assign(secondId);
        start.SetResult();
        await Task.WhenAll(first, second);
        await using AsyncServiceScope readScope = provider.CreateAsyncScope();
        IApplicationDbContext read = readScope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        Assert.Equal(1, await read.Diplomas.CountAsync(d =>
            (d.Id == scenario.DiplomaId || d.Id == secondId) && d.ReviewerId == scenario.ReviewerId));
    }
}
