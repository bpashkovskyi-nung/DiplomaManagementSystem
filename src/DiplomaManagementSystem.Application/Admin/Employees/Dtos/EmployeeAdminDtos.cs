using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Admin.Employees.Dtos;

public sealed record EmployeeListItemDto(
    Guid Id,
    string FullName,
    string Email,
    EmployeeAcademicRank? AcademicRank,
    string? ScientificDegree,
    string? GenitiveDisplayName,
    DateTimeOffset CreatedAt);

public sealed record EmployeeFormDto(
    Guid? Id,
    string FullName,
    string Email,
    EmployeeAcademicRank? AcademicRank = null,
    string? ShortDisplayName = null,
    string? ScientificDegree = null,
    string? GenitiveDisplayName = null);

public sealed record EmployeeDetailsDto(
    Guid Id,
    string FullName,
    string Email,
    EmployeeAcademicRank? AcademicRank,
    string? ScientificDegree,
    string? GenitiveDisplayName,
    bool HasAssignments,
    DateTimeOffset CreatedAt);
