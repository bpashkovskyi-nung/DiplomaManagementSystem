using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Common;

public sealed class EmployeeOrderFormattingTests
{
    [Fact]
    public void FormatHeadLine_WithDegreeRankAndGenitive_UsesAllThree()
    {
        ApplicationUser employee = new()
        {
            FullName = "Петренко Іван",
            ShortDisplayName = "І. Петренко",
            GenitiveDisplayName = "  Івана Петренка  ",
            ScientificDegree = " к.т.н. ",
            AcademicRank = EmployeeAcademicRank.AssociateProfessor,
        };

        Assert.Equal("к.т.н., доц. Івана Петренка", EmployeeOrderNameFormatter.FormatHeadLine(employee));
        Assert.Equal("доц. І. Петренко", EmployeeOrderNameFormatter.Format(employee));
        Assert.Equal("доцент І. Петренко", EmployeeOrderNameFormatter.FormatRoleLine(employee));
    }

    [Fact]
    public void FormatHeadLine_WithoutRankOrGenitive_FallsBackToShortName()
    {
        ApplicationUser employee = new() { FullName = "Петренко Іван", ScientificDegree = "к.т.н." };

        Assert.Equal("к.т.н. Петренко І.", EmployeeOrderNameFormatter.FormatHeadLine(employee));
        Assert.Equal("Петренко І.", EmployeeOrderNameFormatter.Format(employee));
    }

}
