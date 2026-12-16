namespace DiplomaManagementSystem.Web.Areas.Employee.Models;

public sealed record EmployeeSidebarGroup(string Title, IReadOnlyList<EmployeeSidebarLink> Links);
