using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class SecretaryAssignmentHintTests
{
    [Theory]
    [InlineData(SupervisorAssignmentStatus.Rejected, "Студент має обрати іншого керівника.")]
    [InlineData(SupervisorAssignmentStatus.Pending, "Студент має обрати керівника.")]
    public void Build_SecretaryWithoutConfirmedSupervisor_ExplainsNextAction(
        SupervisorAssignmentStatus status, string expected)
    {
        Diploma diploma = new() { SupervisorAssignmentStatus = status };

        var progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(expected, progress.CurrentStepHint);
        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[0].State);
    }

    [Theory]
    [InlineData(true, "Призначте рецензента (форма нижче).")]
    [InlineData(false, "Призначте рецензента після затвердження теми. Сесія заархівована — нові дії недоступні.")]
    public void Build_SecretaryWithoutReviewer_DistinguishesArchivedSession(bool active, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            ReviewAssignmentStatus = ReviewAssignmentStatus.NotAssigned,
            TopicVersions = [new() { VersionNumber = 1, Status = TopicVersionStatus.Approved }],
        };

        var progress = StudentWorkflowProgressBuilder.Build(diploma, active, WorkflowAudience.Secretary);

        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[2].State);
        Assert.Equal(expected, progress.CurrentStepHint);
    }
}
