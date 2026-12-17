namespace DiplomaManagementSystem.Web.Areas.Employee.Models;

public sealed record EmployeeSidebarLink(
    string Text,
    string Controller,
    string Action,
    int Count,
    bool CountsStudents,
    bool IsActive);
