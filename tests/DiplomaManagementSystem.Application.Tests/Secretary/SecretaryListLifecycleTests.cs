using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryListLifecycleTests
{
    [Theory]
    [InlineData(DiplomaLifecycleStatus.SupervisorConfirmed, ReviewAssignmentStatus.NotAssigned, "Очікує подання теми")]
    [InlineData(DiplomaLifecycleStatus.TopicApproved, ReviewAssignmentStatus.NotAssigned, "Очікує призначення рецензента")]
    [InlineData(DiplomaLifecycleStatus.WorkInProgressByStudent, ReviewAssignmentStatus.NotAssigned, "Очікує призначення рецензента")]
    [InlineData(DiplomaLifecycleStatus.WorkInProgressByStudent, ReviewAssignmentStatus.Assigned, "Робота в процесі")]
    public void MapListItem_Lifecycle_ReportsNextStage(
        DiplomaLifecycleStatus lifecycle, ReviewAssignmentStatus review, string expected)
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            LifecycleStatus = lifecycle,
            ReviewAssignmentStatus = review,
        };

        var item = SecretaryDiplomaListProjection.MapListItem(
            diploma, new Dictionary<Guid, ApplicationUser>(), new Dictionary<Guid, string>());

        Assert.Equal(expected, item.DetailedStatusDisplay);
    }

    [Fact]
    public void MapListItem_PendingSupervisorAndReviewer_ShowsBothPeople()
    {
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Pending,
            LifecycleStatus = DiplomaLifecycleStatus.AwaitingSupervisor,
        };

        var item = SecretaryDiplomaListProjection.MapListItem(diploma,
            new Dictionary<Guid, ApplicationUser>
            {
                [supervisor] = new() { FullName = "Керівник" },
                [reviewer] = new() { FullName = "Рецензент" },
            }, new Dictionary<Guid, string>());

        Assert.Equal("Керівника обрано — очікує підтвердження", item.DetailedStatusDisplay);
        Assert.Equal("Керівник", item.SupervisorName);
        Assert.Equal("Рецензент", item.ReviewerName);
    }
}
