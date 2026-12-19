using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class SecretaryTopicProgressTests
{
    [Theory]
    [InlineData(TopicVersionStatus.PendingSupervisor, "Керівник розглядає тему студента.")]
    [InlineData(TopicVersionStatus.PendingHead, "Завідувач кафедри має затвердити тему. Керівник може змінити її до затвердження.")]
    [InlineData(TopicVersionStatus.Rejected, "Студент має подати нову версію теми.")]
    public void Build_SecretaryTopicReview_IdentifiesNextActor(TopicVersionStatus status, string expected)
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            TopicVersions =
            [
                new DiplomaTopicVersion { VersionNumber = 1, Status = TopicVersionStatus.PendingSupervisor },
                new DiplomaTopicVersion { VersionNumber = 2, Status = status },
            ],
        };

        var progress = StudentWorkflowProgressBuilder.Build(diploma, true, WorkflowAudience.Secretary);

        Assert.Equal(expected, progress.CurrentStepHint);
        Assert.Equal(StudentWorkflowStepState.Current, progress.Steps[1].State);
    }

    [Fact]
    public void Build_ArchivedTopicReview_DisablesNewActions()
    {
        Diploma diploma = new()
        {
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            TopicVersions = [new DiplomaTopicVersion { Status = TopicVersionStatus.Rejected }],
        };

        var progress = StudentWorkflowProgressBuilder.Build(diploma, false, WorkflowAudience.Secretary);

        Assert.Contains("Студент має подати нову версію теми.", progress.CurrentStepHint, StringComparison.Ordinal);
        Assert.Contains("Сесія заархівована", progress.CurrentStepHint, StringComparison.Ordinal);
    }
}
