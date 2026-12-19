using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class EmployeeRoleNavigationBoundaryTests
{
    [Fact]
    public void BuildSidebar_WhenReviewerAndHeadAssigned_ShowsOnlyTheirActionsAndCounts()
    {
        EmployeeHomeDto home = new(
        [
            new EmployeeRoleCardDto("ReviewerStudents", "", 2, "Reviewer", "Students", true),
            new EmployeeRoleCardDto("Reviewer", "", 4, "Reviewer", "Pending"),
            new EmployeeRoleCardDto("DepartmentHead", "", 3, "DepartmentHead", "Topics"),
        ]);

        IReadOnlyList<EmployeeSidebarGroup> groups =
            EmployeeRoleNavigationBuilder.BuildSidebar(home, "reviewer", "pending");

        Assert.Equal(2, groups.Count);
        EmployeeSidebarLink active = Assert.Single(groups.SelectMany(group => group.Links), link => link.IsActive);
        Assert.Equal("Reviewer", active.Controller);
        Assert.Equal(4, active.Count);
        Assert.False(active.CountsStudents);
        Assert.DoesNotContain(groups.SelectMany(group => group.Links), link => link.Controller == "Supervisor");

        IReadOnlyList<EmployeeHomeSectionViewModel> sections = EmployeeRoleNavigationBuilder.BuildHomeSections(home.Roles);
        Assert.Equal(2, sections.Count);
        Assert.NotNull(sections[0].StudentListLink);
        Assert.Equal(2, sections[0].StudentListLink!.Count);
        Assert.Equal(4, Assert.Single(sections[0].Items).PendingCount);
        Assert.Null(sections[1].StudentListLink);
        Assert.Equal(3, Assert.Single(sections[1].Items).PendingCount);
    }

    [Fact]
    public void BuildSidebar_WhenRoleIsUnknown_RejectsInvalidConfiguration()
    {
        EmployeeHomeDto home = new([new EmployeeRoleCardDto("Unknown", "", 0, "Admin", "Index")]);

        Assert.Throws<ArgumentOutOfRangeException>(() => EmployeeRoleNavigationBuilder.BuildSidebar(home, "Admin", "Index"));
        Assert.Throws<ArgumentOutOfRangeException>(() => EmployeeRoleNavigationBuilder.BuildHomeSections(home.Roles));
    }

    [Fact]
    public void GetAreaDisplay_WhenAreaIsUnknown_RejectsInvalidConfiguration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EmployeeRoleNavigationBuilder.GetAreaDisplay((EmployeeRoleArea)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => EmployeeRoleNavigationBuilder.GetSubmenuLabel("Unknown"));
    }
}
