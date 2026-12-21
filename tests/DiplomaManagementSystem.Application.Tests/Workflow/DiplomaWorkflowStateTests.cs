using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class DiplomaWorkflowStateTests
{
    [Fact]
    public void StudentBeforeAssignment_CanChooseSupervisor_ButCannotSubmitTopic()
    {
        Diploma diploma = CreateDiploma();
        DiplomaWorkflowState state = DiplomaWorkflowState.From(diploma, WorkflowAudience.Student, new(true));
        Assert.True(state.SessionActive);
        Assert.True(state.Student!.CanSelectSupervisor);
        Assert.False(state.Student.CanSubmitTopic);
        Assert.NotNull(state.Student.SubmitTopicBlockedReason);
        Assert.Null(state.Secretary);
    }

    [Fact]
    public void StudentWithApprovedTopic_RequiresReviewerBeforeWorkSubmission()
    {
        Diploma diploma = CreateDiploma();
        diploma.SupervisorId = Guid.NewGuid();
        diploma.SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed;
        diploma.LifecycleStatus = DiplomaLifecycleStatus.WorkInProgressByStudent;
        diploma.TopicVersions.Add(new() { Status = TopicVersionStatus.Approved });
        DiplomaWorkflowOptions options = new(true, HasStudentWork: true, CanSubmitNewTopic: true);
        DiplomaWorkflowState waiting = DiplomaWorkflowState.From(diploma, WorkflowAudience.Student, options);
        Assert.False(waiting.Student!.CanDeclareWorkReady);
        Assert.False(waiting.Student.CanUploadWork);
        Assert.NotNull(waiting.Student.DeclareWorkReadyBlockedReason);

        diploma.ReviewerId = Guid.NewGuid();
        diploma.ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned;
        DiplomaWorkflowState ready = DiplomaWorkflowState.From(diploma, WorkflowAudience.Student, options);
        Assert.True(ready.Student!.CanDeclareWorkReady);
        Assert.True(ready.Student.CanUploadWork);
        Assert.Null(ready.Student.DeclareWorkReadyBlockedReason);
        Assert.False(ready.Student.ShowTopicSubmissionSection);
    }

    [Fact]
    public void Secretary_CanAssignReviewerAndAdmitAtAppropriateStages()
    {
        Diploma diploma = CreateDiploma();
        diploma.SupervisorId = Guid.NewGuid();
        diploma.SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed;
        DiplomaWorkflowState assigning = DiplomaWorkflowState.From(diploma, WorkflowAudience.Secretary, new(true));
        Assert.True(assigning.Secretary!.CanAssignReviewer);
        Assert.True(assigning.Secretary.CanAddComment);
        Assert.False(assigning.Secretary.CanAdmit);
        Assert.NotNull(assigning.Secretary.AdmitBlockedReason);
        Assert.Null(assigning.Student);

        diploma.LifecycleStatus = DiplomaLifecycleStatus.ReadyForAdmission;
        DiplomaWorkflowState ready = DiplomaWorkflowState.From(diploma, WorkflowAudience.Secretary, new(true));
        Assert.True(ready.Secretary!.CanAdmit);
        diploma.LifecycleStatus = DiplomaLifecycleStatus.Admitted;
        DiplomaWorkflowState admitted = DiplomaWorkflowState.From(diploma, WorkflowAudience.Secretary, new(true));
        Assert.False(admitted.NotAdmitted);
        Assert.False(admitted.Secretary!.CanAdmit);
        Assert.False(admitted.Secretary.CanAddComment);
    }

    [Fact]
    public void ArchivedSession_BlocksActionsForBothAudiences()
    {
        Diploma diploma = CreateDiploma();
        diploma.DefenceSession.Status = DefenceSessionStatus.Archived;
        DiplomaWorkflowState student = DiplomaWorkflowState.From(diploma, WorkflowAudience.Student, new(true));
        DiplomaWorkflowState secretary = DiplomaWorkflowState.From(diploma, WorkflowAudience.Secretary, new(true));
        Assert.False(student.SessionActive);
        Assert.False(student.Student!.CanSelectSupervisor);
        Assert.False(secretary.Secretary!.CanAssignReviewer);
        Assert.False(secretary.Secretary.CanAddComment);
    }

    private static Diploma CreateDiploma() => new()
    {
        DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
    };
}
