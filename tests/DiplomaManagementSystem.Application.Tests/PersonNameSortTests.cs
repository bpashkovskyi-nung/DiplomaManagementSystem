using DiplomaManagementSystem.Application.Common;

namespace DiplomaManagementSystem.Application.Tests;

public sealed class PersonNameSortTests
{
    [Theory]
    [InlineData("Пашковський Богдан", "Пашковський")]
    [InlineData("Куцук Євген", "Куцук")]
    [InlineData("Мокрецька Анастасія", "Мокрецька")]
    [InlineData("Гарасимів Тарас Григорович", "Гарасимів")]
    [InlineData("  Гавриляк   Ілля  ", "Гавриляк")]
    public void SurnameKey_WhenUkrainianPib_ReturnsFirstWord(string fullName, string expectedSurname)
    {
        Assert.Equal(expectedSurname, PersonNameSort.SurnameKey(fullName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SurnameKey_WhenMissing_ReturnsEmpty(string? fullName)
    {
        Assert.Equal(string.Empty, PersonNameSort.SurnameKey(fullName));
    }

    [Fact]
    public void CompareBySurname_WhenSameSurname_SortsByFullName()
    {
        int compare = PersonNameSort.CompareBySurname("Куцук Анна", "Куцук Євген");

        Assert.True(compare < 0);
    }

    [Fact]
    public void CompareBySurname_SortsBySurnameNotGivenName()
    {
        string[] names =
        [
            "Агафонкін Богдан",
            "Мокрецька Анастасія",
            "Куцук Євген",
        ];

        List<string> sorted = names
            .OrderBy(name => name, Comparer<string>.Create(PersonNameSort.CompareBySurname))
            .ToList();

        Assert.Equal(
            ["Агафонкін Богдан", "Куцук Євген", "Мокрецька Анастасія"],
            sorted);
    }
}
