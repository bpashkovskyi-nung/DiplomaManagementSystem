using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Admin;
using DiplomaManagementSystem.Web.Areas.Admin.Models;
using DiplomaManagementSystem.Web.Areas.Employee;
using DiplomaManagementSystem.Web.Areas.Employee.Models;
using DiplomaManagementSystem.Web.Areas.Secretary;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class AreaNavigationTests
{
    [Fact]
    public void EmployeeRoleNavigation_BuildSidebar_ShowsOnlyAssignedRolesAndActiveRoute()
    {
        IReadOnlyList<EmployeeSidebarGroup> groups = EmployeeRoleNavigationBuilder.BuildSidebar(
            CreateMultiRoleHome(), "Supervisor", "Students");

        Assert.Equal(2, groups.Count);
        Assert.Equal(EmployeePageTitles.SupervisorRole, groups[0].Title);
        Assert.Equal(EmployeePageTitles.AntiPlagiarismRole, groups[1].Title);
        Assert.Equal(5, groups[0].Links.Count);
        EmployeeSidebarLink active = Assert.Single(groups.SelectMany(group => group.Links), link => link.IsActive);
        Assert.Equal("Supervisor", active.Controller);
        Assert.Equal("Students", active.Action);
        Assert.True(active.CountsStudents);
        Assert.DoesNotContain(groups.SelectMany(group => group.Links), link => link.Controller == "Reviewer");
        Assert.DoesNotContain(groups.SelectMany(group => group.Links), link => link.Controller == "DepartmentHead");
    }

    [Fact]
    public void EmployeeRoleNavigation_BuildSidebar_SingleRoleDoesNotExposeOtherRoles()
    {
        IReadOnlyList<EmployeeSidebarGroup> groups = EmployeeRoleNavigationBuilder.BuildSidebar(
            CreateSupervisorOnlyHome(), "AntiPlagiarism", "Pending");

        EmployeeSidebarGroup group = Assert.Single(groups);
        Assert.Equal(EmployeePageTitles.SupervisorRole, group.Title);
        Assert.Equal(3, group.Links.Count);
        Assert.All(group.Links, link => Assert.Equal("Supervisor", link.Controller));
        Assert.DoesNotContain(group.Links, link => link.IsActive);
    }

    [Fact]
    public void EmployeeRoleNavigation_BuildSidebar_DetailsHighlightsStudentsWithoutDuplicateRoutes()
    {
        EmployeeHomeDto home = CreateSupervisorOnlyHome();
        home = new EmployeeHomeDto([.. home.Roles, home.Roles[0]]);
        IReadOnlyList<EmployeeSidebarGroup> groups = EmployeeRoleNavigationBuilder.BuildSidebar(
            home, "Supervisor", "Details");

        EmployeeSidebarGroup group = Assert.Single(groups);
        Assert.Equal(3, group.Links.Count);
        EmployeeSidebarLink active = Assert.Single(group.Links, link => link.IsActive);
        Assert.Equal("Students", active.Action);
        Assert.Equal(EmployeePageTitles.MyStudentsNav, active.Text);
        Assert.Equal(group.Links.Count, group.Links.Select(link => (link.Controller, link.Action)).Distinct().Count());
    }

    [Fact]
    public void EmployeeRoleNavigation_BuildSidebar_NoRoles_ReturnsNoGroups()
    {
        Assert.Empty(EmployeeRoleNavigationBuilder.BuildSidebar(new EmployeeHomeDto([]), "Home", "Index"));
    }

    [Fact]
    public void EmployeeRoleNavigation_BuildHomeSections_GroupsRolesByArea()
    {
        IReadOnlyList<EmployeeHomeSectionViewModel> sections =
            EmployeeRoleNavigationBuilder.BuildHomeSections(CreateMultiRoleHome().Roles);

        Assert.Equal(2, sections.Count);
        Assert.Equal(EmployeePageTitles.SupervisorRole, sections[0].Title);
        Assert.Equal(4, sections[0].Items.Count);
        Assert.NotNull(sections[0].StudentListLink);
        Assert.Equal(EmployeePageTitles.MyStudentsNav, sections[0].StudentListLink!.Text);
        Assert.Equal(EmployeePageTitles.AntiPlagiarismRole, sections[1].Title);
        Assert.Single(sections[1].Items);
        Assert.Equal(EmployeePageTitles.AntiPlagiarismRole, sections[1].Items[0].RoleDisplay);
    }

    [Fact]
    public void EmployeeRoleNavigation_GetSubmenuLabel_ReturnsShortLabels()
    {
        Assert.Equal(EmployeePageTitles.MyStudentsNav, EmployeeRoleNavigationBuilder.GetSubmenuLabel("SupervisorStudents"));
        Assert.Equal(EmployeePageTitles.ConfirmStudentRequestNav, EmployeeRoleNavigationBuilder.GetSubmenuLabel("SupervisorPendingStudents"));
        Assert.Equal(EmployeePageTitles.SubmitExternalReviewNav, EmployeeRoleNavigationBuilder.GetSubmenuLabel("Reviewer"));
        Assert.Equal(EmployeePageTitles.AntiPlagiarismRole, EmployeeRoleNavigationBuilder.GetSubmenuLabel("AntiPlagiarism"));
        Assert.Equal(EmployeePageTitles.SupervisorProgress, EmployeeRoleNavigationBuilder.GetSubmenuLabel("SupervisorProgress"));
    }

    [Fact]
    public void SecretaryNavigation_DiplomaDetailsBack_ContainsOnlyDiplomasList()
    {
        IReadOnlyList<SecretaryNavLink> links = SecretaryNavigation.DiplomaDetailsBack(DefenceSessionType.Master);

        Assert.Single(links);
        Assert.Equal("Diplomas", links[0].Controller);
        Assert.Equal("Index", links[0].Action);
    }

    [Fact]
    public void AdminNavigation_DefenceSessionsBack_LinksToHome()
    {
        IReadOnlyList<AdminNavLink> links = AdminNavigation.DefenceSessionsBack();

        Assert.Single(links);
        Assert.Equal(AdminPageTitles.Home, links[0].Text);
        Assert.Equal("Home", links[0].Controller);
        Assert.Equal("Index", links[0].Action);
    }

    [Fact]
    public void AdminNavigation_SessionBack_LinksToSessionDetails()
    {
        var sessionId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        IReadOnlyList<AdminNavLink> links = AdminNavigation.SessionBack(sessionId);

        Assert.Single(links);
        Assert.Equal(AdminPageTitles.DefenceSession, links[0].Text);
        Assert.Equal("DefenceSessions", links[0].Controller);
        Assert.Equal("Details", links[0].Action);
        Assert.Equal(sessionId.ToString(), links[0].RouteValues!["id"]);
    }

    [Fact]
    public void AdminNavigation_StudentsBack_LinksToStudents()
    {
        var sessionId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        IReadOnlyList<AdminNavLink> links = AdminNavigation.StudentsBack(sessionId);

        Assert.Single(links);
        Assert.Equal("Students", links[0].Controller);
        Assert.Equal(sessionId.ToString(), links[0].RouteValues!["defenceSessionId"]);
    }

    private static EmployeeHomeDto CreateSupervisorOnlyHome() =>
        new(
        [
            new EmployeeRoleCardDto(
                "SupervisorStudents",
                EmployeePageTitles.MyStudents,
                2,
                "Supervisor",
                "Students",
                CountsStudents: true),
            new EmployeeRoleCardDto(
                "SupervisorPendingStudents",
                EmployeePageTitles.ConfirmStudentRequest,
                1,
                "Supervisor",
                "PendingStudents"),
            new EmployeeRoleCardDto(
                "SupervisorProgress",
                EmployeePageTitles.SupervisorProgress,
                0,
                "Supervisor",
                "Progress"),
        ]);

    private static EmployeeHomeDto CreateMultiRoleHome() =>
        new(
        [
            new EmployeeRoleCardDto(
                "SupervisorStudents",
                EmployeePageTitles.MyStudents,
                2,
                "Supervisor",
                "Students",
                CountsStudents: true),
            new EmployeeRoleCardDto(
                "SupervisorPendingStudents",
                EmployeePageTitles.ConfirmStudentRequest,
                1,
                "Supervisor",
                "PendingStudents"),
            new EmployeeRoleCardDto(
                "SupervisorTopicReviews",
                EmployeePageTitles.ApproveTopicAsSupervisor,
                0,
                "Supervisor",
                "TopicReviews"),
            new EmployeeRoleCardDto(
                "SupervisorFeedback",
                EmployeePageTitles.SubmitSupervisorFeedback,
                0,
                "Supervisor",
                "Checkpoints"),
            new EmployeeRoleCardDto(
                "SupervisorProgress",
                EmployeePageTitles.SupervisorProgress,
                0,
                "Supervisor",
                "Progress"),
            new EmployeeRoleCardDto(
                "AntiPlagiarism",
                EmployeePageTitles.AntiPlagiarism,
                3,
                "AntiPlagiarism",
                "Pending"),
        ]);
}
