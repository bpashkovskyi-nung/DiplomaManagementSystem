using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests;

public sealed class SecretarySupervisorHintTests
{
    [Theory]
    [InlineData(SupervisorAssignmentStatus.Pending, true, "Очікується підтвердження керівником запиту студента.")]
    [InlineData(SupervisorAssignmentStatus.Pending, false, "Студент має обрати керівника.")]
    [InlineData(SupervisorAssignmentStatus.Rejected, true, "Студент має обрати іншого керівника.")]
    public void Build_SecretarySupervisorStep_ExplainsAssignmentState(
        SupervisorAssignmentStatus status, bool assigned, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = status,
            SupervisorId = assigned ? Guid.NewGuid() : null,
        };

        var progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(expected, progress.CurrentStepHint);
    }
}
