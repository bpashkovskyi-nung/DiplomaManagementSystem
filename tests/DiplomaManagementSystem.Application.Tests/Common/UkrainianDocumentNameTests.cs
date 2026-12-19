using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Documents;

namespace DiplomaManagementSystem.Application.Tests.Common;

public sealed class UkrainianDocumentNameTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("  Шевченко  ", "Шевченка")]
    [InlineData("Ковальський", "Ковальського")]
    [InlineData("Ковальцький", "Ковальцького")]
    [InlineData("Іванова", "Іванової")]
    [InlineData("Лев", "Лева")]
    [InlineData("Марта", "Марта")]
    public void ToGenitiveSurname_ProducesDocumentForm(string input, string expected)
    {
        Assert.Equal(expected, UkrainianNameDeclension.ToGenitiveSurname(input));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("  Василь ", "Василя")]
    [InlineData("Петро", "Петра")]
    [InlineData("Андрій", "Андрія")]
    [InlineData("Олена", "Олена")]
    [InlineData("Іван", "Івана")]
    public void ToGenitiveFirstName_ProducesDocumentForm(string input, string expected)
    {
        Assert.Equal(expected, UkrainianNameDeclension.ToGenitiveFirstName(input));
    }

    [Theory]
    [InlineData(1, "першого")]
    [InlineData(2, "другого")]
    [InlineData(3, "третього")]
    [InlineData(4, "четвертого")]
    [InlineData(5, "п'ятого")]
    [InlineData(6, "шостого")]
    [InlineData(7, "7-го")]
    public void FormatGenitive_Course_ProducesDocumentLabel(int course, string expected)
    {
        Assert.Equal(expected, CourseUkrainianLabel.FormatGenitive(course));
    }
}
