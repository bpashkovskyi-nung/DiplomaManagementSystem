using DiplomaManagementSystem.Application;
using DiplomaManagementSystem.Web.Areas.Admin.Models;

namespace DiplomaManagementSystem.Web.Areas.Admin;

internal static class AdminNavigation
{
    public static IReadOnlyList<AdminNavLink> HomeBack() =>
    [
        new(AdminPageTitles.Home, "Home", "Index"),
    ];

    public static IReadOnlyList<AdminNavLink> ActivityLogBack() => HomeBack();

    public static IReadOnlyList<AdminNavLink> DefenceSessionsBack() => HomeBack();

    public static IReadOnlyList<AdminNavLink> EmployeesBack() =>
    [
        new(AdminPageTitles.Home, "Home", "Index"),
        new(AdminPageTitles.Employees, "Employees", "Index"),
    ];

    public static IReadOnlyList<AdminNavLink> SpecialtiesBack() =>
    [
        new(AdminPageTitles.Home, "Home", "Index"),
        new(AdminPageTitles.Specialties, "Specialties", "Index"),
    ];

    public static IReadOnlyList<AdminNavLink> SessionBack(Guid defenceSessionId) =>
    [
        new(AdminPageTitles.DefenceSession, "DefenceSessions", "Details", SessionRoute(defenceSessionId)),
    ];

    public static IReadOnlyList<AdminNavLink> StudentsBack(Guid defenceSessionId) =>
    [
        new(AdminPageTitles.Students, "Students", "Index", StudentsRoute(defenceSessionId)),
    ];

    public static IReadOnlyList<AdminNavLink> GroupsBack(Guid defenceSessionId) =>
    [
        new(AdminPageTitles.StudyGroups, "StudyGroups", "Index", StudentsRoute(defenceSessionId)),
    ];

    public static AdminSessionChromeViewModel SessionChrome(
        Guid defenceSessionId,
        string sessionLabel,
        string activeTab) =>
        new()
        {
            DefenceSessionId = defenceSessionId,
            SessionLabel = sessionLabel,
            ActiveTab = activeTab,
        };

    private static Dictionary<string, string> SessionRoute(Guid defenceSessionId) =>
        new() { ["id"] = defenceSessionId.ToString() };

    private static Dictionary<string, string> StudentsRoute(Guid defenceSessionId) =>
        new() { ["defenceSessionId"] = defenceSessionId.ToString() };
}
