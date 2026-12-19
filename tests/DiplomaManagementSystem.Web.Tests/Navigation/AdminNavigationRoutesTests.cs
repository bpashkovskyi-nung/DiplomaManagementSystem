using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Web.Areas.Admin;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class AdminNavigationRoutesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Back_AdministrationLists_ReturnsHomeAndCurrentList(bool employees)
    {
        IReadOnlyList<AdminNavLink> links = employees ? AdminNavigation.EmployeesBack() : AdminNavigation.SpecialtiesBack();
        Assert.Equal(2, links.Count);
        Assert.Equal(AdminPageTitles.Home, links[0].Text);
        Assert.Equal("Home", links[0].Controller);
        Assert.Equal(employees ? "Employees" : "Specialties", links[1].Controller);
        Assert.Equal("Index", links[1].Action);
    }

    [Fact]
    public void GroupsBack_UsesDefenceSessionRouteForGroupList()
    {
        Guid session = Guid.NewGuid();
        AdminNavLink link = Assert.Single(AdminNavigation.GroupsBack(session));
        Assert.Equal("StudyGroups", link.Controller);
        Assert.Equal("Index", link.Action);
        Assert.Equal(session.ToString(), link.RouteValues!["defenceSessionId"]);
    }

    [Fact]
    public void SessionChrome_PreservesSelectedSessionAndTab()
    {
        Guid session = Guid.NewGuid();
        AdminSessionChromeViewModel model = AdminNavigation.SessionChrome(session, "2026", "Students");
        Assert.Equal(session, model.DefenceSessionId);
        Assert.Equal("2026", model.SessionLabel);
        Assert.Equal("Students", model.ActiveTab);
    }

    [Fact]
    public void ActivityLogBack_ReturnsHome()
    {
        AdminNavLink link = Assert.Single(AdminNavigation.ActivityLogBack());
        Assert.Equal("Home", link.Controller);
        Assert.Equal("Index", link.Action);
    }
}
