using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Employee;

internal sealed class EmployeeHomeService(
    IEmployeeHomeQueries employeeHomeQueries,
    IAnnualRoleQueries annualRoleQueries,
    ISupervisorWorkflowService supervisorWorkflowService,
    ISupervisorDiplomaListService supervisorDiplomaListService,
    IReviewerDiplomaListService reviewerDiplomaListService,
    IDepartmentHeadWorkflowService departmentHeadWorkflowService,
    IAdmissionReviewService admissionReviewService,
    CurrentDepartmentResolver currentDepartmentResolver) : IEmployeeHomeService
{
    public async Task<EmployeeHomeDto> GetSidebarAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        Guid departmentId = await currentDepartmentResolver.ResolveRequiredEmployeeDepartmentIdAsync(
            employeeId, cancellationToken);
        List<EmployeeRoleCardDto> roles = [];

        bool supervisor = await employeeHomeQueries.CountPendingSupervisorStudentsAsync(employeeId, cancellationToken) > 0
                          || await employeeHomeQueries.CountPendingSupervisorTopicsAsync(employeeId, cancellationToken) > 0
                          || await employeeHomeQueries.HasAnySupervisorDiplomasAsync(employeeId, departmentId, cancellationToken);
        bool reviewer = await employeeHomeQueries.CountPendingReviewerAssignmentsAsync(employeeId, cancellationToken) > 0
                        || await employeeHomeQueries.HasAnyReviewerDiplomasAsync(employeeId, departmentId, cancellationToken);

        if (supervisor)
        {
            roles.Add(new("SupervisorStudents", EmployeePageTitles.MyStudents, 0, "Supervisor", "Students", true));
            roles.Add(new("SupervisorPendingStudents", EmployeePageTitles.ConfirmStudentRequest, 0, "Supervisor", "PendingStudents"));
            roles.Add(new("SupervisorTopicReviews", EmployeePageTitles.ApproveTopicAsSupervisor, 0, "Supervisor", "TopicReviews"));
            roles.Add(new("SupervisorFeedback", EmployeePageTitles.SubmitSupervisorFeedback, 0, "Supervisor", "Checkpoints"));
            roles.Add(new("SupervisorProgress", EmployeePageTitles.SupervisorProgress, 0, "Supervisor", "Progress"));
        }

        if (reviewer)
        {
            roles.Add(new("ReviewerStudents", EmployeePageTitles.MyReviewStudents, 0, "Reviewer", "Students", true));
            roles.Add(new("Reviewer", EmployeePageTitles.SubmitExternalReview, 0, "Reviewer", "Assignments"));
        }

        if ((await annualRoleQueries.GetSessionIdsAsync(employeeId, AnnualRoleType.DepartmentHead, cancellationToken)).Count > 0)
        {
            roles.Add(new("DepartmentHeadStudents", EmployeePageTitles.DepartmentHeadStudents, 0, "DepartmentHead", "Students", true));
            roles.Add(new("DepartmentHead", EmployeePageTitles.ApproveTopicAsDepartmentHead, 0, "DepartmentHead", "PendingTopics"));
        }

        if ((await annualRoleQueries.GetSessionIdsAsync(employeeId, AnnualRoleType.AntiPlagiarismOfficer, cancellationToken)).Count > 0)
        {
            roles.Add(new("AntiPlagiarism", EmployeePageTitles.AntiPlagiarism, 0, "AntiPlagiarism", "Pending"));
        }

        if ((await annualRoleQueries.GetSessionIdsAsync(employeeId, AnnualRoleType.FormattingReviewer, cancellationToken)).Count > 0)
        {
            roles.Add(new("FormattingReview", EmployeePageTitles.FormattingReview, 0, "FormattingReview", "Pending"));
        }

        return new EmployeeHomeDto(roles);
    }

    public async Task<EmployeeHomeDto> GetHomeAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        Guid departmentId = await currentDepartmentResolver.ResolveRequiredEmployeeDepartmentIdAsync(
            employeeId,
            cancellationToken);

        List<EmployeeRoleCardDto> roles = [];

        int pendingStudents = (await supervisorWorkflowService.GetPendingStudentsAsync(employeeId, cancellationToken)).Count;
        int pendingSupervisorTopics = (await supervisorWorkflowService.GetTopicReviewsAsync(employeeId, cancellationToken)).Count;
        bool isSupervisor = pendingStudents > 0
                            || pendingSupervisorTopics > 0
                            || await employeeHomeQueries.HasAnySupervisorDiplomasAsync(
                                employeeId,
                                departmentId,
                                cancellationToken);

        int pendingReviewerAssignments = (await admissionReviewService.GetReviewerAssignmentsAsync(
            employeeId,
            cancellationToken)).Count;

        bool isReviewer = pendingReviewerAssignments > 0
                          || await employeeHomeQueries.HasAnyReviewerDiplomasAsync(
                              employeeId,
                              departmentId,
                              cancellationToken);

        if (isSupervisor)
        {
            SupervisorDiplomaListPageDto studentsPage = await supervisorDiplomaListService.GetListAsync(
                employeeId,
                new DiplomaListFilterDto(null, null, null, null, null, null),
                cancellationToken);

            roles.Add(new EmployeeRoleCardDto(
                "SupervisorStudents",
                EmployeePageTitles.MyStudents,
                studentsPage.Items.Count,
                "Supervisor",
                "Students",
                CountsStudents: true));
        }

        if (isReviewer)
        {
            ReviewerDiplomaListPageDto reviewStudentsPage = await reviewerDiplomaListService.GetListAsync(
                employeeId,
                new DiplomaListFilterDto(null, null, null, null, null, null),
                cancellationToken);

            roles.Add(new EmployeeRoleCardDto(
                "ReviewerStudents",
                EmployeePageTitles.MyReviewStudents,
                reviewStudentsPage.Items.Count,
                "Reviewer",
                "Students",
                CountsStudents: true));
        }

        if (isSupervisor)
        {
            roles.Add(new EmployeeRoleCardDto(
                "SupervisorPendingStudents",
                EmployeePageTitles.ConfirmStudentRequest,
                pendingStudents,
                "Supervisor",
                "PendingStudents"));

            roles.Add(new EmployeeRoleCardDto(
                "SupervisorTopicReviews",
                EmployeePageTitles.ApproveTopicAsSupervisor,
                pendingSupervisorTopics,
                "Supervisor",
                "TopicReviews"));
        }

        List<Guid> departmentHeadSessionIds = await annualRoleQueries.GetSessionIdsAsync(
            employeeId,
            AnnualRoleType.DepartmentHead,
            cancellationToken);

        if (departmentHeadSessionIds.Count > 0)
        {
            int departmentStudents = (await departmentHeadWorkflowService.GetStudentsOverviewAsync(
                employeeId,
                cancellationToken: cancellationToken)).Count;
            int pendingHeadTopics = (await departmentHeadWorkflowService.GetPendingTopicsAsync(employeeId, cancellationToken)).Count;

            roles.Add(new EmployeeRoleCardDto(
                "DepartmentHeadStudents",
                EmployeePageTitles.DepartmentHeadStudents,
                departmentStudents,
                "DepartmentHead",
                "Students",
                CountsStudents: true));

            roles.Add(new EmployeeRoleCardDto(
                "DepartmentHead",
                EmployeePageTitles.ApproveTopicAsDepartmentHead,
                pendingHeadTopics,
                "DepartmentHead",
                "PendingTopics"));
        }

        int pendingSupervisorFeedback = (await admissionReviewService.GetSupervisorFeedbackPendingAsync(
            employeeId,
            cancellationToken)).Count;

        if (isSupervisor)
        {
            roles.Add(new EmployeeRoleCardDto(
                "SupervisorFeedback",
                EmployeePageTitles.SubmitSupervisorFeedback,
                pendingSupervisorFeedback,
                "Supervisor",
                "Checkpoints"));

            roles.Add(new EmployeeRoleCardDto(
                "SupervisorProgress",
                EmployeePageTitles.SupervisorProgress,
                0,
                "Supervisor",
                "Progress"));
        }

        if (isReviewer)
        {
            roles.Add(new EmployeeRoleCardDto(
                "Reviewer",
                EmployeePageTitles.SubmitExternalReview,
                pendingReviewerAssignments,
                "Reviewer",
                "Assignments"));
        }

        List<Guid> antiPlagiarismSessionIds = await annualRoleQueries.GetSessionIdsAsync(
            employeeId,
            AnnualRoleType.AntiPlagiarismOfficer,
            cancellationToken);

        if (antiPlagiarismSessionIds.Count > 0)
        {
            int pendingAntiPlagiarism = (await admissionReviewService.GetAntiPlagiarismPendingAsync(
                employeeId,
                cancellationToken)).Count;

            roles.Add(new EmployeeRoleCardDto(
                "AntiPlagiarism",
                EmployeePageTitles.AntiPlagiarism,
                pendingAntiPlagiarism,
                "AntiPlagiarism",
                "Pending"));
        }

        List<Guid> formattingSessionIds = await annualRoleQueries.GetSessionIdsAsync(
            employeeId,
            AnnualRoleType.FormattingReviewer,
            cancellationToken);

        if (formattingSessionIds.Count > 0)
        {
            int pendingFormatting = (await admissionReviewService.GetFormattingReviewPendingAsync(
                employeeId,
                cancellationToken)).Count;

            roles.Add(new EmployeeRoleCardDto(
                "FormattingReview",
                EmployeePageTitles.FormattingReview,
                pendingFormatting,
                "FormattingReview",
                "Pending"));
        }

        return new EmployeeHomeDto(roles);
    }
}
