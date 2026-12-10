using System.Globalization;

using DiplomaManagementSystem.Application.Identity;

namespace DiplomaManagementSystem.Application.Common;

public static class EmployeeOrderNameFormatter
{
    public static string Format(ApplicationUser employee)
    {
        string shortName = ShortName(employee);

        if (employee.AcademicRank is not { } rank)
        {
            return shortName;
        }

        string abbreviation = AcademicRankLabels.GetAbbreviation(rank);
        return string.IsNullOrEmpty(abbreviation)
            ? shortName
            : $"{abbreviation} {shortName}";
    }

    public static string FormatRoleLine(ApplicationUser employee)
    {
        string shortName = ShortName(employee);
        if (employee.AcademicRank is not { } rank)
        {
            return shortName;
        }

        string rankName = AcademicRankLabels.GetDisplayName(rank).ToLower(CultureInfo.GetCultureInfo("uk-UA"));
        return string.IsNullOrEmpty(rankName)
            ? shortName
            : $"{rankName} {shortName}";
    }

    public static string FormatHeadLine(ApplicationUser employee)
    {
        string name = string.IsNullOrWhiteSpace(employee.GenitiveDisplayName)
            ? ShortName(employee)
            : employee.GenitiveDisplayName.Trim();
        string? degree = string.IsNullOrWhiteSpace(employee.ScientificDegree)
            ? null
            : employee.ScientificDegree.Trim();
        string? rank = employee.AcademicRank is { } academicRank
            ? AcademicRankLabels.GetAbbreviation(academicRank)
            : null;
        if (string.IsNullOrEmpty(rank))
        {
            rank = null;
        }

        if (degree is not null && rank is not null)
        {
            return $"{degree}, {rank} {name}";
        }

        if (rank is not null)
        {
            return $"{rank} {name}";
        }

        if (degree is not null)
        {
            return $"{degree} {name}";
        }

        return name;
    }

    private static string ShortName(ApplicationUser employee) =>
        string.IsNullOrWhiteSpace(employee.ShortDisplayName)
            ? AcademicNameFormatter.ToShortDisplayName(employee.FullName)
            : employee.ShortDisplayName.Trim();
}
