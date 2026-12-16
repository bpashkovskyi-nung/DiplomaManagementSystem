using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

namespace DiplomaManagementSystem.Web.Areas.Employee;

internal static class EmployeeRoleNavigationBuilder
{
    public static IReadOnlyList<EmployeeSidebarGroup> BuildSidebar(
        EmployeeHomeDto home,
        string currentController,
        string currentAction)
    {
        Dictionary<EmployeeRoleArea, List<EmployeeRoleCardDto>> cardsByArea = GroupCards(home.Roles);
        return cardsByArea
            .OrderBy(pair => (int)pair.Key)
            .Select(pair => new EmployeeSidebarGroup(
                GetAreaDisplay(pair.Key),
                pair.Value
                    .DistinctBy(card => (card.Controller, card.Action))
                    .Select(card => new EmployeeSidebarLink(
                        GetSubmenuLabel(card.RoleKey),
                        card.Controller,
                        card.Action,
                        card.PendingCount,
                        card.CountsStudents,
                        IsSubmenuActive(card, currentController, currentAction)))
                    .ToList()))
            .ToList();
    }

    public static IReadOnlyList<EmployeeHomeSectionViewModel> BuildHomeSections(IReadOnlyList<EmployeeRoleCardDto> roles)
    {
        Dictionary<EmployeeRoleArea, List<EmployeeRoleCardDto>> cardsByArea = GroupCards(roles);
        List<EmployeeHomeSectionViewModel> sections = [];

        AddSectionIfPresent(sections, cardsByArea, EmployeeRoleArea.Supervisor, EmployeePageTitles.SupervisorRole);
        AddSectionIfPresent(sections, cardsByArea, EmployeeRoleArea.Reviewer, EmployeePageTitles.ReviewerRole);
        AddSectionIfPresent(sections, cardsByArea, EmployeeRoleArea.DepartmentHead, EmployeePageTitles.DepartmentHeadRole);
        AddSectionIfPresent(sections, cardsByArea, EmployeeRoleArea.AntiPlagiarism, EmployeePageTitles.AntiPlagiarismRole);
        AddSectionIfPresent(sections, cardsByArea, EmployeeRoleArea.FormattingReview, EmployeePageTitles.FormattingReviewRole);

        return sections;
    }

    private static void AddSectionIfPresent(
        List<EmployeeHomeSectionViewModel> sections,
        Dictionary<EmployeeRoleArea, List<EmployeeRoleCardDto>> cardsByArea,
        EmployeeRoleArea area,
        string title)
    {
        if (cardsByArea.TryGetValue(area, out List<EmployeeRoleCardDto>? cards))
        {
            sections.Add(CreateSection(title, cards));
        }
    }

    public static EmployeeRoleArea ResolveArea(string roleKey) => roleKey switch
    {
        "SupervisorStudents" or "SupervisorPendingStudents" or "SupervisorTopicReviews" or "SupervisorFeedback"
            or "SupervisorProgress" => EmployeeRoleArea.Supervisor,
        "ReviewerStudents" or "Reviewer" => EmployeeRoleArea.Reviewer,
        "DepartmentHead" or "DepartmentHeadStudents" => EmployeeRoleArea.DepartmentHead,
        "AntiPlagiarism" => EmployeeRoleArea.AntiPlagiarism,
        "FormattingReview" => EmployeeRoleArea.FormattingReview,
        _ => throw new ArgumentOutOfRangeException(nameof(roleKey), roleKey, "Unknown employee role key."),
    };

    public static string GetAreaDisplay(EmployeeRoleArea area) => area switch
    {
        EmployeeRoleArea.Supervisor => EmployeePageTitles.SupervisorRole,
        EmployeeRoleArea.Reviewer => EmployeePageTitles.ReviewerRole,
        EmployeeRoleArea.DepartmentHead => EmployeePageTitles.DepartmentHeadRole,
        EmployeeRoleArea.AntiPlagiarism => EmployeePageTitles.AntiPlagiarismRole,
        EmployeeRoleArea.FormattingReview => EmployeePageTitles.FormattingReviewRole,
        _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
    };

    public static string GetSubmenuLabel(string roleKey) => roleKey switch
    {
        "SupervisorStudents" or "ReviewerStudents" => EmployeePageTitles.MyStudentsNav,
        "SupervisorPendingStudents" => EmployeePageTitles.ConfirmStudentRequestNav,
        "SupervisorTopicReviews" => EmployeePageTitles.ApproveTopicNav,
        "SupervisorFeedback" => EmployeePageTitles.SubmitSupervisorFeedbackNav,
        "SupervisorProgress" => EmployeePageTitles.SupervisorProgress,
        "Reviewer" => EmployeePageTitles.SubmitExternalReviewNav,
        "DepartmentHeadStudents" => EmployeePageTitles.DepartmentHeadStudents,
        "DepartmentHead" => EmployeePageTitles.ApproveTopicNav,
        "AntiPlagiarism" => EmployeePageTitles.AntiPlagiarismRole,
        "FormattingReview" => EmployeePageTitles.FormattingReviewRole,
        _ => throw new ArgumentOutOfRangeException(nameof(roleKey), roleKey, "Unknown employee role key."),
    };

    private static Dictionary<EmployeeRoleArea, List<EmployeeRoleCardDto>> GroupCards(
        IReadOnlyList<EmployeeRoleCardDto> roles)
    {
        Dictionary<EmployeeRoleArea, List<EmployeeRoleCardDto>> cardsByArea = [];

        foreach (EmployeeRoleCardDto role in roles)
        {
            EmployeeRoleArea area = ResolveArea(role.RoleKey);
            if (!cardsByArea.TryGetValue(area, out List<EmployeeRoleCardDto>? cards))
            {
                cards = [];
                cardsByArea[area] = cards;
            }

            cards.Add(role);
        }

        return cardsByArea;
    }

    private static EmployeeHomeSectionViewModel CreateSection(
        string title,
        IReadOnlyList<EmployeeRoleCardDto> cards)
    {
        EmployeeRoleCardDto? studentListCard = cards.FirstOrDefault(card => card.CountsStudents);
        IReadOnlyList<EmployeeRoleCardDto> queueCards = cards.Where(card => !card.CountsStudents).ToList();

        return new EmployeeHomeSectionViewModel
        {
            Title = title,
            StudentListLink = studentListCard is null
                ? null
                : new EmployeeHomeStudentListLinkViewModel
                {
                    Text = GetSubmenuLabel(studentListCard.RoleKey),
                    Count = studentListCard.PendingCount,
                    Controller = studentListCard.Controller,
                    Action = studentListCard.Action,
                },
            Items = queueCards
                .Select(card => new EmployeeHomeItemViewModel
                {
                    RoleKey = card.RoleKey,
                    RoleDisplay = GetSubmenuLabel(card.RoleKey),
                    PendingCount = card.PendingCount,
                    Controller = card.Controller,
                    Action = card.Action,
                    CountsStudents = false,
                    IsStudentList = false,
                })
                .ToList(),
        };
    }

    private static bool IsSubmenuActive(EmployeeRoleCardDto card, string controller, string action)
    {
        if (string.Equals(card.Controller, controller, StringComparison.OrdinalIgnoreCase)
            && string.Equals(card.Action, action, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(controller, "Supervisor", StringComparison.OrdinalIgnoreCase)
               && string.Equals(action, "Details", StringComparison.OrdinalIgnoreCase)
               && string.Equals(card.Controller, "Supervisor", StringComparison.OrdinalIgnoreCase)
               && string.Equals(card.Action, "Students", StringComparison.OrdinalIgnoreCase);
    }
}
