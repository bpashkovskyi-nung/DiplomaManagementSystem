using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Integration.Tests.Support;
using DiplomaManagementSystem.Integration.Tests.Web;

using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Integration.Tests.Scenarios;

[Collection(nameof(IntegrationCollection))]
public sealed class SecretaryDiplomaListScenarioTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task GetList_FilterByLifecycle_ReturnsMatchingDiploma()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunTopicApprovalAsync(scope.ServiceProvider, scenario);

        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();
        DiplomaListPageDto? page = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(
                LifecycleStatus: DiplomaLifecycleStatus.TopicApproved,
                SupervisorAssignmentStatus: null,
                StudyGroupId: null,
                Search: null),
            CancellationToken.None);

        Assert.NotNull(page);
        Assert.Contains(page.Items, item => item.Id == scenario.DiplomaId);
    }

    [Fact]
    public async Task GetList_SearchByStudentName_ReturnsMatchingDiploma()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();

        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();
        DiplomaListPageDto? page = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(
                LifecycleStatus: null,
                SupervisorAssignmentStatus: null,
                StudyGroupId: null,
                Search: "Student One"),
            CancellationToken.None);

        Assert.NotNull(page);
        Assert.Contains(page.Items, item => item.Id == scenario.DiplomaId);
    }

    [Fact]
    public async Task GetList_ComboFilterLifecycleAndAdmissionStep_ReturnsMatchingDiploma()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        await WorkflowScenarioRunner.RunUpToSupervisorFeedbackStepAsync(scope.ServiceProvider, scenario);

        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();
        DiplomaListPageDto? page = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(
                LifecycleStatus: DiplomaLifecycleStatus.AwaitingSupervisorFeedback,
                SupervisorAssignmentStatus: null,
                StudyGroupId: null,
                Search: null),
            CancellationToken.None);

        Assert.NotNull(page);
        Assert.Contains(page.Items, item => item.Id == scenario.DiplomaId);
    }

    [Fact]
    public async Task GetList_WhenSessionNotFound_ReturnsNull()
    {
        IntegrationTestGuards.RequireDatabase(fixture);

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();

        DiplomaListPageDto? page = await listService.GetListAsync(
            Guid.NewGuid(),
            new DiplomaListFilterDto(null, null, null, null),
            CancellationToken.None);

        Assert.Null(page);
    }

    [Fact]
    public async Task GetList_FilterByStudyGroup_ReturnsMatchingDiploma()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(fixture.CreateProvider())
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = fixture.CreateProvider().CreateAsyncScope();
        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();
        DiplomaListPageDto? page = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(
                LifecycleStatus: null,
                SupervisorAssignmentStatus: null,
                StudyGroupId: scenario.GroupId,
                Search: null),
            CancellationToken.None);

        Assert.NotNull(page);
        Assert.Contains(page.Items, item => item.Id == scenario.DiplomaId);
        Assert.DoesNotContain(page.Items, item => item.StudyGroupName != scenario.StudyGroupName);
    }

    [Fact]
    public async Task GetList_FilterByLifecycleStatus_ReturnsMatchingStatus()
    {
        IntegrationTestGuards.RequireDatabase(fixture);
        await using ServiceProvider provider = fixture.CreateProvider();
        Assert.IsType<IntegrationTestEmailSender>(provider.GetRequiredService<IEmailSender>());
        await using DiplomaManagementSystemWebApplicationFactory factory = fixture.CreateWebFactory();
        Assert.IsType<IntegrationTestEmailSender>(factory.Services.GetRequiredService<IEmailSender>());
        IntegrationScenario scenario = await new IntegrationScenarioBuilder(provider)
            .SeedFullScenarioAsync();

        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ISecretaryDiplomaListService listService = scope.ServiceProvider.GetRequiredService<ISecretaryDiplomaListService>();
        DiplomaListPageDto? page = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(
                LifecycleStatus: DiplomaLifecycleStatus.AwaitingSupervisor,
                SupervisorAssignmentStatus: null,
                StudyGroupId: null,
                Search: null),
            CancellationToken.None);

        Assert.NotNull(page);
        Assert.Contains(page.Items, item => item.Id == scenario.DiplomaId);
        Assert.All(page.Items, item => Assert.Equal(DiplomaLifecycleStatus.AwaitingSupervisor, item.LifecycleStatus));
        DiplomaListPageDto? other = await listService.GetListAsync(
            scenario.SessionId,
            new DiplomaListFilterDto(DiplomaLifecycleStatus.WorkInProgressByStudent, null, null, null),
            CancellationToken.None);
        Assert.NotNull(other);
        Assert.DoesNotContain(other.Items, item => item.Id == scenario.DiplomaId);
    }
}
