using DiplomaManagementSystem.Web.Navigation;

using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class AppNavigationTests
{
    [Theory]
    [InlineData("Secretary", "Diplomas", "Index", "Secretary", "Diplomas", "Index", "page")]
    [InlineData("Secretary", "Diplomas", "Details", "Secretary", "Diplomas", "Index", "location")]
    [InlineData("Secretary", "Diplomas", "Details", "Student", "Diploma", "Index", null)]
    [InlineData("Secretary", "Reports", "Index", "Secretary", "Diplomas", "Index", null)]
    public void CurrentLocation_IdentifiesPageAndParentSection(string area, string controller, string action,
        string targetArea, string targetController, string targetAction, string? expected)
    {
        ViewContext context = new() { RouteData = new RouteData() };
        context.RouteData.Values["area"] = area;
        context.RouteData.Values["controller"] = controller;
        context.RouteData.Values["action"] = action;

        Assert.Equal(expected, AppNavigation.CurrentLocation(context, targetArea, targetController, targetAction));
    }

    [Theory]
    [InlineData("Secretary", "Diplomas", "Details", "Secretary", "Diplomas", "Details", true)]
    [InlineData("Secretary", "Diplomas", "Details", "secretary", "diplomas", "details", true)]
    [InlineData("Student", "Diplomas", "Details", "Secretary", "Diplomas", "Details", false)]
    [InlineData("Secretary", "Diplomas", "Details", "Secretary", "Diplomas", "Index", false)]
    public void IsCurrent_MatchesCompleteRoute(string area, string controller, string action,
        string targetArea, string targetController, string targetAction, bool expected)
    {
        ViewContext context = new() { RouteData = new RouteData() };
        context.RouteData.Values["area"] = area;
        context.RouteData.Values["controller"] = controller;
        context.RouteData.Values["action"] = action;
        context.RouteData.Values["defenceSessionId"] = Guid.NewGuid();

        Assert.Equal(expected, AppNavigation.IsCurrent(context, targetArea, targetController, targetAction));
    }

    [Theory]
    [InlineData("Admin", "Адміністрування кафедри")]
    [InlineData("Employee", "Кабінет викладача")]
    [InlineData("Secretary", "Кабінет секретаря")]
    [InlineData("Student", "Кабінет студента")]
    [InlineData("SuperAdmin", "Управління системою")]
    [InlineData(null, null)]
    [InlineData("Account", null)]
    public void AreaLabel_KnownAndUnknownAreas_ReturnsContextLabel(string? area, string? expected)
    {
        Assert.Equal(expected, AppNavigation.AreaLabel(area));
    }
}
