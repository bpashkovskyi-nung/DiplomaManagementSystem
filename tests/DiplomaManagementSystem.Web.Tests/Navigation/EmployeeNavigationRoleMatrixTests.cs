using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Employee;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class EmployeeNavigationRoleMatrixTests
{
    [Theory]
    [InlineData("SupervisorPendingStudents", "Supervisor", "PendingStudents", "Підтвердити заявку студента")]
    [InlineData("Reviewer", "Reviewer", "Pending", "Надіслати рецензію")]
    [InlineData("DepartmentHead", "DepartmentHead", "Topics", "Затвердити тему")]
    [InlineData("FormattingReview", "FormattingReview", "Pending", "Провести нормоконтроль")]
    [InlineData("AntiPlagiarism", "AntiPlagiarism", "Pending", "Перевірити на антиплагіат")]
    public void Sidebar_RoleCard_PreservesRouteCountAndActiveState(
        string key, string controller, string action, string label)
    {
        foreach (int count in new[] { 0, 3 })
        {
            EmployeeHomeDto home = new([new EmployeeRoleCardDto(key, "unused", count, controller, action)]);
            EmployeeSidebarLink link = Assert.Single(
                Assert.Single(EmployeeRoleNavigationBuilder.BuildSidebar(home, controller, action)).Links);
            Assert.Equal(label, link.Text);
            Assert.Equal(controller, link.Controller);
            Assert.Equal(action, link.Action);
            Assert.Equal(count, link.Count);
            Assert.True(link.IsActive);
            Assert.False(link.CountsStudents);
            EmployeeSidebarLink other = Assert.Single(
                Assert.Single(EmployeeRoleNavigationBuilder.BuildSidebar(home, "Other", action)).Links);
            Assert.False(other.IsActive);
        }
    }

    [Fact]
    public void Sidebar_SameActionDifferentControllers_ActivatesOnlyCurrentRole()
    {
        EmployeeHomeDto home = new(
        [
            new EmployeeRoleCardDto("FormattingReview", "", 0, "FormattingReview", "Pending"),
            new EmployeeRoleCardDto("AntiPlagiarism", "", 2, "AntiPlagiarism", "Pending"),
        ]);
        IReadOnlyList<EmployeeSidebarGroup> groups =
            EmployeeRoleNavigationBuilder.BuildSidebar(home, "AntiPlagiarism", "Pending");
        EmployeeSidebarLink active = Assert.Single(groups.SelectMany(group => group.Links), link => link.IsActive);
        Assert.Equal("AntiPlagiarism", active.Controller);
        Assert.Equal(2, active.Count);
        Assert.Equal(2, groups.Count);
    }
}
