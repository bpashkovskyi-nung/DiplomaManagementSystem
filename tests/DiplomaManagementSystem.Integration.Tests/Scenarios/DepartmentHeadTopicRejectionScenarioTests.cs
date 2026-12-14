using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Integration.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class DepartmentHeadTopicRejectionScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task HeadRejectsTopic_TopicMarkedRejected()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;

        await WorkflowScenarioRunner.RunUpToTopicSubmittedAsync(services, scenario);
        Guid versionId = await WorkflowScenarioRunner.GetPendingTopicVersionIdAsync(
            services,
            scenario.StudentId);

        ISupervisorWorkflowService supervisorService = services.GetRequiredService<ISupervisorWorkflowService>();
        await supervisorService.ApproveTopicAsync(
            scenario.SupervisorId,
            new ApproveTopicDto(versionId, null),
            CancellationToken.None);

        IDepartmentHeadWorkflowService headService = services.GetRequiredService<IDepartmentHeadWorkflowService>();
        await headService.RejectTopicAsync(
            scenario.HeadId,
            new ReviewTopicDto(versionId, "Тема потребує перегляду"),
            CancellationToken.None);

        DiplomaDetailsDto details = await IntegrationScenarioAssertions.GetDiplomaDetailsAsync(services, scenario);
        IntegrationScenarioAssertions.AssertTopicRejected(details);
    }

    [Fact]
    public async Task HeadReadMethods_ReturnAssignedSessionsAndStudentOverview()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        IDepartmentHeadWorkflowService headService = scope.ServiceProvider
            .GetRequiredService<IDepartmentHeadWorkflowService>();

        IReadOnlyList<(Guid SessionId, string Label)> sessions = await headService.ListSessionsAsync(
            scenario.HeadId,
            CancellationToken.None);
        IReadOnlyList<DepartmentHeadStudentOverviewDto> overview = await headService.GetStudentsOverviewAsync(
            scenario.HeadId,
            scenario.SessionId,
            CancellationToken.None);

        Assert.Contains(sessions, item => item.SessionId == scenario.SessionId);
        DepartmentHeadStudentOverviewDto student = Assert.Single(overview);
        Assert.Equal("Student One", student.StudentFullName);
        Assert.Equal(scenario.StudyGroupName, student.StudyGroupName);
        Assert.Null(student.TopicTitle);

        Guid unassignedEmployeeId = Guid.NewGuid();
        Assert.Empty(await headService.ListSessionsAsync(unassignedEmployeeId, CancellationToken.None));
        Assert.Empty(await headService.GetStudentsOverviewAsync(unassignedEmployeeId, cancellationToken: CancellationToken.None));
        Assert.Empty(await headService.GetPendingTopicsAsync(unassignedEmployeeId, CancellationToken.None));
    }
}
